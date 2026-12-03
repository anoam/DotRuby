# DotRuby

DotRuby is my personal experiment in building a Ruby interpreter on .NET. It’s developed by AI with minimal human intervention.

## Current goals

- Run existing Ruby source code unchanged, including code that uses Ruby’s standard library.
- Let Ruby code use .NET libraries in place of native dependencies.
- Take at most 5× as long as CRuby on each selected benchmark.

## Current status

Source snapshot `4fb9335`, verified on December 4, 2026.

**Ruby support.** DotRuby runs a subset of Ruby that includes classes and modules, blocks and lambdas, exceptions, and some forms of pattern matching. Core coverage includes integers, floats, strings, arrays, hashes, and many `Enumerable` methods. Range iteration supports integers, strings, and symbols. Regular expressions are still missing.

**Standard library.** DotRuby can load Ruby source through `require` and `require_relative`. The upstream `base64` library runs from source and passes the selected RubySpec checks. Broader standard-library support is still in progress.

### Tests

The Release build passed 12,468 tests with zero failures or skips. RubySpec counts cover selected cases across Ruby 3.3, 3.4, and 4.0. [Test report](reports/4fb9335/tests.md)

| Suite | Passed |
| --- | ---: |
| Interpreter tests | 12,084 |
| RubySpec language | 225 |
| RubySpec core | 81 |
| RubySpec standard library (`base64`) | 78 |

### Benchmarks

Release build timings compared with CRuby 3.3.5 on Linux x86-64. [Benchmark report](reports/4fb9335/benchmarks.md)

| Suite | DotRuby time / CRuby time | Within 5× |
| --- | ---: | ---: |
| Full process runs | 1.84×–3.14× | 8 of 8 |
| Prepared scripts | 0.94×–40.42× | 10 of 48 |

## Support

If you’re curious to see where this goes, feel free to [chip in](https://web.tribute.tg/d/Vyr) for a few AI tokens.
