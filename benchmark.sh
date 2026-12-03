#!/usr/bin/env bash
set -euo pipefail

usage() {
    cat <<'HELP'
Usage:
  ./benchmark.sh [--samples N] [--statements N] [--ruby PATH]
  ./benchmark.sh --prepared RUNS [--samples N] [--statements N] [--ruby PATH]
  ./benchmark.sh --times=N script.rb

The default suite measures complete processes. With --prepared, the runtime
suite reports repeated execution after preparation, with CRuby YJIT disabled.
With --times on a single script, each engine
prepares the script once and reports read, preparation, and execution times.
All modes build Release in a fresh temporary directory. RUBY_BIN overrides
the CRuby executable.
HELP
}

if [[ ${1:-} == --help || ${1:-} == -h ]]; then
    usage
    exit 0
fi

root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
ruby_bin="${RUBY_BIN:-ruby}"
if [[ -z ${RUBY_BIN:-} && $(command -v ruby) == */shims/ruby ]] && command -v rbenv >/dev/null; then
    ruby_bin="$(rbenv which ruby)"
fi

project=Interpreter
prepared=false
for argument in "$@"; do
    if [[ $argument == --prepared || $argument == --prepared=* ]]; then
        project=ManualTesting
        prepared=true
        break
    fi
done
if [[ ${1:-} == --times=* ]]; then
    if [[ $# != 2 || ! ${1#--times=} =~ ^[0-9]*[1-9][0-9]*$ ]]; then
        usage >&2
        exit 2
    fi
    project=ManualTesting
fi

build_dir="$(mktemp -d "${TMPDIR:-/tmp}/dotruby-benchmark.XXXXXXXX")"
trap 'rm -rf -- "$build_dir"' EXIT
dotnet build "$root/$project/$project.csproj" --configuration Release \
    --artifacts-path "$build_dir" --disable-build-servers -m:1 >&2

executable="$build_dir/bin/$project/release/$project"
if [[ $project == Interpreter || $prepared == true ]]; then
    python3 "$root/Benchmarks/compare.py" "$executable" --ruby "$ruby_bin" "$@"
else
    cruby_runner="$root/ManualTesting/repeat_cruby.rb"
    "$executable" --times=1 "$2" > "$build_dir/dotruby.stdout" 2> "$build_dir/dotruby.stderr" ||
        { cat "$build_dir/dotruby.stderr" >&2; exit 1; }
    "$ruby_bin" "$cruby_runner" --times=1 "$2" > "$build_dir/cruby.stdout" 2> "$build_dir/cruby.stderr" ||
        { cat "$build_dir/cruby.stderr" >&2; exit 1; }
    diff -u -- "$build_dir/cruby.stdout" "$build_dir/dotruby.stdout"

    printf 'DotRuby: ' >&2
    "$executable" "$1" "$2" > /dev/null
    printf 'CRuby:   ' >&2
    "$ruby_bin" "$cruby_runner" "$1" "$2" > /dev/null
fi
