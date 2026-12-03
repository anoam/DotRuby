#!/usr/bin/env python3
"""Compare complete processes or repeated execution of prepared Ruby scripts."""

import argparse
from pathlib import Path
import random
import statistics
import subprocess
import tempfile
import time


def workloads(count):
    return {
        "startup": ("", b""),
        "single_puts": ('puts "Hello"\n', b"Hello\n"),
        "require_source": ('puts require_relative("loader_fixture"), LoaderFixtureValue\n', b"true\n42\n"),
        "local_copy": ("a = 1\nb = a\n" + "a = b\n" * count + "puts a\n", b"1\n"),
        "integer_add": ("a = 0\n" + "a = a + 1\n" * count + "puts a\n", f"{count}\n".encode()),
        "string_literal": ('s = ""\n' + 's = "value: 42"\n' * count + "puts s\n", b"value: 42\n"),
        "interpolation": (
            'value = 42\ns = ""\n' + 's = "value: #{value}"\n' * count + "puts s\n",
            b"value: 42\n",
        ),
        "growing_string": ('s = ""\n' + 's = "#{s}x"\n' * count + "puts s\n", b"x" * count + b"\n"),
    }


def runtime_workloads(count):
    expected = f"{count}\n".encode()
    loop = f"i = 0\nwhile i < {count}\n  i = i + 1\nend\nputs i\n"
    state = """\
class State
  def initialize
    @value = 0
  end
end
"""
    counter = state + """\
class Counter < State
  def increment
    @value = @value + 1
  end
end
"""
    call_loop = f"i = 0\nwhile i < {count}\n  i = counter.increment\nend\nputs i\n"
    growth = min(count, 4000)
    big_start = 1 << 62
    big_end = big_start + count
    modular_base = -(1 << 90) + 3
    modular_exponent = (1 << 72) + 9
    modulus = -((1 << 89) - 1)
    coerced_divisor = "divisor = Object.new\nclass << divisor\n  private def coerce(value); [value, 2]; end\nend\n"
    return {
        "locals_while": (loop, expected),
        "require_cached_relative": (
            'require_relative "loader_fixture"\ni = 0\nskipped = 0\n'
            f'while i < {count}\n  skipped += 1 unless require_relative "loader_fixture"\n  i += 1\nend\n'
            'puts skipped, LoaderFixtureValue\n',
            expected + b"42\n",
        ),
        "integer_times": (f"i = 0\n{count}.times {{ i = i + 1 }}\nputs i\n", expected),
        "lambda_call": (
            f"i = 0\nstep = ->(delta) {{ i += delta }}\nwhile i < {count}\n  step.call(1)\nend\nputs i\n",
            expected,
        ),
        "lambda_return": (
            "i = 0\nstep = ->(delta) do\n  return i += delta\nend\n"
            f"while i < {count}\n  step.call(1)\nend\nputs i\n",
            expected,
        ),
        "lambda_ensure": (
            "i = 0\nensured = 0\nstep = ->(delta) do\n  begin\n    i += delta\n"
            "  ensure\n    ensured += 1\n  end\nend\n"
            f"while i < {count}\n  step.call(1)\nend\nputs i, ensured\n",
            expected * 2,
        ),
        "lambda_return_ensure": (
            "i = 0\nensured = 0\nstep = ->(delta) do\n  begin\n    return i += delta\n"
            "  ensure\n    ensured += 1\n  end\nend\n"
            f"while i < {count}\n  step.call(1)\nend\nputs i, ensured\n",
            expected * 2,
        ),
        "global_counter": (
            f"$counter = 0\nwhile $counter < {count}\n  $counter += 1\nend\nputs $counter\n",
            expected,
        ),
        "symbol_interpolation": (
            f'i = 0\nwhile i < {count}\n  key = :"value#{{i}}x"\n  i += 1\nend\nputs key\n',
            f"value{count - 1}x\n".encode(),
        ),
        "logical_negation": (
            f"i = 0\nflag = false\nwhile i < {count}\n  flag = !flag\n  i += 1\nend\nputs flag\n",
            b"true\n" if count % 2 else b"false\n",
        ),
        "integer_parity": (
            f"i = 0\nmatches = 0\nlarge = {big_start + 1}\nwhile i < {count}\n"
            "  matches += 1 if i.even?\n  matches += 1 if large.odd?\n  i += 1\nend\nputs matches\n",
            f"{count + (count + 1) // 2}\n".encode(),
        ),
        "integer_divide": (
            f"i = 0\ndivisor = 2\nwhile i < {count}\n  result = i / divisor\n  i += 1\nend\nputs result\n",
            f"{(count - 1) // 2}\n".encode(),
        ),
        "mixed_float_divide": (
            f"i = 0\ndivisor = 2.0\nwhile i < {count}\n  result = i / divisor\n  i += 1\nend\nputs result\n",
            f"{(count - 1) / 2.0}\n".encode(),
        ),
        "big_integer_float_divide": (
            f"i = 0\nnumerator = {big_start + 513}\ndivisor = 1.0\nwhile i < {count}\n"
            "  result = numerator / divisor\n  i += 1\nend\nputs result\n",
            b"4.611686018427389e+18\n",
        ),
        "integer_coerced_divide": (
            coerced_divisor + f"i = 0\nwhile i < {count}\n  result = i / divisor\n  i += 1\nend\nputs result\n",
            f"{(count - 1) // 2}\n".encode(),
        ),
        "float_coerced_divide": (
            coerced_divisor + f"i = 0\nwhile i < {count}\n  result = 13.0 / divisor\n  i += 1\nend\nputs result\n",
            b"6.5\n",
        ),
        "integer_power": (
            f"i = 0\nwhile i < {count}\n"
            "  small = i ** 3\n  large = i ** 32\n  i += 1\nend\nputs small, large\n",
            f"{(count - 1) ** 3}\n{(count - 1) ** 32}\n".encode(),
        ),
        "integer_modular_power": (
            f"base = {modular_base}\nexponent = {modular_exponent}\nmodulus = {modulus}\n"
            f"i = 0\nwhile i < {count}\n  result = (base + i).pow(exponent, modulus)\n"
            "  i += 1\nend\nputs result\n",
            f"{pow(modular_base + count - 1, modular_exponent, modulus)}\n".encode(),
        ),
        "array_append": (
            f"a = []\ni = 0\nwhile i < {count}\n  a << i\n  i += 1\nend\nputs a\n",
            "".join(f"{i}\n" for i in range(count)).encode(),
        ),
        "nested_array_equality": (
            f"left = [[1, 2], [3, 4]]\nright = [[1, 2], [3, 4]]\n"
            f"i = 0\nmatched = 0\nwhile i < {count}\n"
            "  matched += 1 if left == right\n  i += 1\nend\nputs matched\n",
            expected,
        ),
        "multiple_assignment": (
            f"x = 1\ny = 2\ni = 0\nwhile i < {count}\n  x, y = y, x\n  i += 1\nend\nputs x, y\n",
            b"2\n1\n" if count % 2 else b"1\n2\n",
        ),
        "array_splat": (
            f"base = [1, 2]\ni = 0\nwhile i < {count}\n  a = [*base, i]\n  i += 1\nend\nputs a\n",
            f"1\n2\n{count - 1}\n".encode(),
        ),
        "call_splat": (
            f"def step(n, delta); n + delta; end\nargs = [1]\ni = 0\nwhile i < {count}\n"
            "  i = step(i, *args)\nend\nputs i\n",
            expected,
        ),
        "hash_find_pattern": (
            f"value = {{items: [0, 1, 2, 3]}}\ni = 0\nmatched = 0\nwhile i < {count}\n"
            "  case value\n  in {items: [*, 1, 2, *]}\n    matched += 1\n  end\n  i += 1\nend\nputs matched\n",
            expected,
        ),
        "positional_parameters": (
            f"def step(n, delta = 1, *rest, tail)\n  n + delta + tail\nend\n"
            f"i = 0\nwhile i < {count}\n  i = step(i, 0)\nend\nputs i\n",
            expected,
        ),
        "keyword_parameters": (
            f"def step(n, delta:, fallback: 0); n + delta + fallback; end\ni = 0\nwhile i < {count}\n"
            "  i = step(i, delta: 1)\nend\nputs i\n",
            expected,
        ),
        "range_case": (
            f"band = 0...{count}\ni = 0\nmatched = 0\nwhile i < {count}\n"
            "  case i\n  when band\n    matched += 1\n  end\n  i += 1\nend\nputs matched\n",
            expected,
        ),
        "conditional_assignment": (
            f"i = 0\nwhile i < {count}\n  x = nil\n  x ||= 1\n  x &&= 2\n  i += 1\nend\nputs i, x\n",
            f"{count}\n2\n".encode(),
        ),
        "hash_splat": (
            f"base = {{a: 1, b: 2}}\ni = 0\nwhile i < {count}\n  h = {{**base, b: 3, c: i}}\n  i += 1\nend\n"
            "puts h[:a], h[:b], h[:c]\n",
            f"1\n3\n{count - 1}\n".encode(),
        ),
        "ruby_yield": (
            f"def run(limit)\n  i = 0\n  while i < limit\n    yield i, 1\n    i += 1\n  end\nend\n"
            f"total = 0\nrun({count}) {{ |i, step| total += step }}\nputs total\n",
            expected,
        ),
        "array_each": (f"i = 0\n[{', '.join(['1'] * count)}].each {{ |n| i = i + n }}\nputs i\n", expected),
        "big_integer_add": (
            f"i = {big_start}\nwhile i < {big_end}\n  i = i + 1\nend\nputs i\n",
            f"{big_end}\n".encode(),
        ),
        "instance_method": (counter + "counter = Counter.new\n" + call_loop, expected),
        "module_function_call": (
            "module CounterOperations\n  module_function\n  def increment(value); value + 1; end\nend\n"
            f"i = 0\nwhile i < {count}\n  i = CounterOperations.increment(i)\nend\nputs i\n",
            expected,
        ),
        "singleton_super": (
            counter + "counter = Counter.new\nclass << counter\n  def increment; super; end\nend\n" + call_loop,
            expected,
        ),
        "inherited_method": (
            counter + "class Derived < Counter; end\ncounter = Derived.new\n" + call_loop, expected,
        ),
        "included_method": (
            state + "module Step\n  def increment; @value = @value + 1; end\nend\n"
            "class Mixed < State; include Step; end\ncounter = Mixed.new\n" + call_loop,
            expected,
        ),
        "prepend_super": (
            counter + "module Wrapper\n  def increment; super; end\nend\n"
            "class Counter; prepend Wrapper; end\ncounter = Counter.new\n" + call_loop,
            expected,
        ),
        "interpolation_loop": (
            f'i = 0\ns = ""\nwhile i < {count}\n  i = i + 1\n  s = "value: #{{i}}"\nend\nputs s\n',
            f"value: {count}\n".encode(),
        ),
        "binary_retag": (
            'text = "é\\x00😀"\ni = 0\ntotal = 0\n'
            f'while i < {count}\n  total += text.b.bytesize\n  i += 1\nend\nputs total\n',
            f"{count * 7}\n".encode(),
        ),
        "utf8_length": (
            'text = "é😀"\ni = 0\ntotal = 0\n'
            f'while i < {count}\n  total += text.length\n  i += 1\nend\nputs total\n',
            f"{count * 2}\n".encode(),
        ),
        "base64_pack": (
            'input = ["A\\xFF\\x00Base64 payload".b]\ni = 0\n'
            f'while i < {count}\n  encoded = input.pack("m0")\n  i += 1\nend\nputs encoded\n',
            b"Qf8AQmFzZTY0IHBheWxvYWQ=\n",
        ),
        "hash_element_update": (
            'values = {counter: 0}\ni = 0\n'
            f'while i < {count}\n  values[:counter] = values[:counter] + 1\n  i += 1\nend\n'
            'puts values[:counter]\n',
            expected,
        ),
        "base64_unpack1": (
            'input = "Qf8AQmFzZTY0IHBheWxvYWQ="\ni = 0\ntotal = 0\n'
            f'while i < {count}\n  total += input.unpack1("m0").bytesize\n  i += 1\nend\nputs total\n',
            f"{count * 17}\n".encode(),
        ),
        "base64_urlsafe_unpadded": (
            'input = "_w"\ni = 0\ntotal = 0\n'
            f'while i < {count}\n'
            '  encoded = input.ljust((input.length + 3) & ~3, "=")\n'
            '  encoded.tr!("-_", "+/")\n'
            '  total += encoded.unpack1("m0").bytesize\n'
            '  i += 1\nend\nputs total\n',
            expected,
        ),
        "string_append_loop": (
            f's = ""\ni = 0\nwhile i < {count}\n  s << "x"\n  i += 1\nend\nputs s.bytesize\n',
            expected,
        ),
        "string_concat_loop": (
            f's = ""\ni = 0\nwhile i < {count}\n  s.concat("x")\n  i += 1\nend\nputs s.bytesize\n',
            expected,
        ),
        "growing_string_loop": (
            f'i = 0\ns = ""\nwhile i < {growth}\n  i = i + 1\n  s = "#{{s}}x"\nend\nputs s\n',
            b"x" * growth + b"\n",
        ),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dotruby", type=Path, help="path to the Release Interpreter executable")
    parser.add_argument("--ruby", default="ruby", help="CRuby executable (use the real binary to bypass version-manager shims)")
    parser.add_argument("--statements", type=int, default=10000, help="repetitions per workload in a single script")
    parser.add_argument("--samples", type=int, default=15, help="timed process launches per workload and engine")
    parser.add_argument("--prepared", type=int, metavar="RUNS", help="executions per sample after one preparation")
    args = parser.parse_args()
    if args.statements < 1 or args.samples < 2:
        parser.error("--statements must be positive and --samples must be at least 2")
    if args.prepared is not None and args.prepared < 1:
        parser.error("--prepared must be positive")

    dotruby = [str(args.dotruby.resolve())]
    cruby = [args.ruby]
    if args.prepared:
        runner = Path(__file__).resolve().parents[1] / "ManualTesting" / "repeat_cruby.rb"
        cruby += ["--disable-yjit", str(runner)]
    engines = {"CRuby": cruby, "DotRuby": dotruby}
    cases = runtime_workloads(args.statements) if args.prepared else workloads(args.statements)
    rng = random.Random(42)

    def run(command, stdout):
        result = subprocess.run(command, stdout=stdout, stderr=subprocess.PIPE)
        if result.returncode:
            raise SystemExit(f"{' '.join(command)} failed:\n{result.stderr.decode(errors='replace')}")
        return result

    with tempfile.TemporaryDirectory() as directory:
        directory = Path(directory)
        (directory / "loader_fixture.rb").write_text("LoaderFixtureValue = 42\n", encoding="utf-8")
        commands = {}
        for name, (source, expected) in cases.items():
            script = directory / f"{name}.rb"
            script.write_text(source, encoding="utf-8")
            for engine, executable in engines.items():
                once = [*executable, "--times=1", str(script)] if args.prepared else [*executable, str(script)]
                result = run(once, subprocess.PIPE)
                if result.stdout != expected:
                    raise SystemExit(f"Unexpected output for {engine} / {name}")
                commands[name, engine] = (
                    [*executable, f"--times={args.prepared}", str(script)] if args.prepared else once
                )

        timings = {key: [] for key in commands}
        order = list(commands)
        for sample in range(args.samples + 2):
            rng.shuffle(order)
            for key in order:
                start = time.perf_counter_ns()
                result = run(commands[key], subprocess.DEVNULL)
                elapsed = (time.perf_counter_ns() - start) / 1_000_000
                if sample >= 2:
                    if args.prepared:
                        timing = next(line for line in result.stderr.decode().splitlines() if line.startswith("runs="))
                        fields = dict(field.split("=", 1) for field in timing.split())
                        elapsed = float(fields["execution_ms"])
                    timings[key].append(elapsed)

    if args.prepared:
        print(f"{args.prepared:,} executions per sample; {args.statements:,} iterations per execution "
              f"(growing string capped at 4,000); CRuby without YJIT")
    else:
        print(f"{args.statements:,} repeated statements")
    print(f"Median of {args.samples} samples per case and engine")
    print(f"{'Workload':<22} {'CRuby (ms)':>12} {'DotRuby (ms)':>14} {'DotRuby/CRuby':>15}")
    for name in cases:
        cruby = statistics.median(timings[name, "CRuby"])
        dotruby = statistics.median(timings[name, "DotRuby"])
        ratio = f"{dotruby / cruby:.2f}x" if cruby else "n/a"
        print(f"{name:<22} {cruby:12.2f} {dotruby:14.2f} {ratio:>15}")


if __name__ == "__main__":
    main()
