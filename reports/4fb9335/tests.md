# Test report

DotRuby source snapshot `4fb9335fcb1a5b0ac8f7ed7e92b1ae95dd1e65c6`, tested on December 4, 2026 using a Release build on Linux x86-64 with .NET SDK 9.0.124 and runtime 9.0.23.

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Interpreter tests | 12,084 | 0 | 0 |
| RubySpec language | 225 | 0 | 0 |
| RubySpec core | 81 | 0 | 0 |
| RubySpec standard library (`base64`) | 78 | 0 | 0 |
| **Total** | **12,468** | **0** | **0** |

The RubySpec adapter runs selected upstream cases for control flow and boolean operators, integer operations, and Base64. The table shows how many cases passed for each upstream Ruby release.

| Upstream Ruby release | Passed |
| --- | ---: |
| 3.3.14 | 127 |
| 3.4.13 | 127 |
| 4.0.10 | 130 |

To reproduce the test run from the source snapshot, use the .NET 9 SDK and a C compiler on Linux.

```sh
dotnet test DotRuby.sln -c Release --logger trx
```
