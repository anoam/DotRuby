# DotRuby

DotRuby is my personal experiment in building a Ruby interpreter on .NET. It’s developed by AI with minimal human intervention.

## Current goals

- Run existing Ruby source code unchanged, including code that uses Ruby’s standard library.
- Let Ruby code use .NET libraries in place of native dependencies.
- Take at most 5× as long as CRuby on each selected benchmark.

## Current status

Source snapshot `84a2960`, verified on December 14, 2026.

**Ruby support.** DotRuby runs a subset of Ruby that includes classes and modules, blocks and lambdas, exceptions, and some forms of pattern matching. Regular expressions are still missing.

This release expands numeric compatibility with integer bit operations, rounding, division and remainder methods, and `Integer.sqrt`, `gcd`, and `lcm`. It adds more floating-point operations and constants, including `Float::NAN`, `Float::INFINITY`, `Math::PI`, and `Math::E`.

Strings gain byte searches, successor methods, and freezing, along with fixes to byte slicing. `Integer`, `Array`, `Hash`, and `String` now support their Ruby `try_convert` methods. Hash literals more closely match CRuby when storing string keys.

**Standard library.** DotRuby can load Ruby source through `require` and `require_relative`. The upstream `base64` library runs from source and passes the selected RubySpec checks. Broader standard-library support is still in progress.

### Tests

The Release build passed 15,714 tests with zero failures or skips. RubySpec counts cover selected cases across Ruby 3.3, 3.4, and 4.0. [Test report](reports/84a2960/tests.md)

| Suite | Passed |
| --- | ---: |
| Interpreter tests | 15,330 |
| RubySpec language | 225 |
| RubySpec core | 81 |
| RubySpec standard library (`base64`) | 78 |

### Benchmarks

Release build timings compared with CRuby 3.3.5 on Linux x86-64. [Benchmark report](reports/84a2960/benchmarks.md)

| Suite | DotRuby time / CRuby time | Within 5× |
| --- | ---: | ---: |
| Full process runs | 1.85×–3.32× | 8 of 8 |
| Prepared scripts | 1.09×–45.52× | 10 of 48 |

## Third-party notices

- **Prism 1.6.0** is the native Ruby parser. Copyright 2022–present, Shopify Inc. The bundled UTF-8 decoder retains Bjoern Hoehrmann’s copyright notice. [MIT license](Parser/Prism/LICENSE.md), [decoder notice](Parser/Prism/src/encoding.c#L2214).
- **CRuby and Unicode** provide the data used to derive the Unicode 15.0 casing tables. [CRuby license](Interpreter/Unicode/CRuby-COPYING.txt), [two-clause BSD license](Interpreter/Unicode/CRuby-BSDL.txt), [CRuby legal notices (including Onigmo and Oniguruma)](Interpreter/Unicode/CRuby-LEGAL.txt), [Unicode data license](Interpreter/Unicode/UNICODE-LICENSE.txt).
- **RubySpec** supplies selected tests for Ruby [3.3.14](RubySpec.Tests/Upstream/3.3.14/LICENSE), [3.4.13](RubySpec.Tests/Upstream/3.4.13/LICENSE), and [4.0.10](RubySpec.Tests/Upstream/4.0.10/LICENSE). The linked MIT notices accompany the imported tests.
- **Ruby Base64** is bundled with the RubySpec fixtures. The license texts accompany each copy. Ruby 3.3.14 [COPYING](RubySpec.Tests/Upstream/3.3.14/stdlib/base64/COPYING) and [BSDL](RubySpec.Tests/Upstream/3.3.14/stdlib/base64/BSDL). Ruby 3.4.13 [LICENSE](RubySpec.Tests/Upstream/3.4.13/stdlib/base64/LICENSE.txt). Ruby 4.0.10 [COPYING](RubySpec.Tests/Upstream/4.0.10/stdlib/base64/COPYING) and [BSDL](RubySpec.Tests/Upstream/4.0.10/stdlib/base64/BSDL).
- The test projects restore [xUnit.net 2.9.0](https://www.nuget.org/packages/xunit/2.9.0) and its [Visual Studio runner 2.8.2](https://www.nuget.org/packages/xunit.runner.visualstudio/2.8.2) under Apache-2.0, and [Microsoft.NET.Test.Sdk 17.11.1](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/17.11.1) under MIT.

## Support

If you’re curious to see where this goes, feel free to [chip in](https://web.tribute.tg/d/Vyr) for a few AI tokens.
