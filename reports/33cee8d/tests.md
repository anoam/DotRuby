# Test report

DotRuby source snapshot `33cee8d9593b3377ae4a4a1c7171813bf1531931`, tested on December 18, 2026 using a Release build on Linux x86-64 with .NET SDK 9.0.124 and runtime 9.0.23.

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Interpreter tests | 17,071 | 0 | 0 |
| RubySpec language | 225 | 0 | 0 |
| RubySpec core | 81 | 0 | 0 |
| RubySpec standard library (`base64`) | 78 | 0 | 0 |
| **Total** | **17,455** | **0** | **0** |

The RubySpec adapter runs selected upstream cases for control flow and boolean operators, integer operations, and Base64.

| Upstream Ruby release | Passed |
| --- | ---: |
| 3.3.14 | 127 |
| 3.4.13 | 127 |
| 4.0.10 | 130 |

The RubySpec inventory, MSpec registration, and reconciliation utilities also passed their 16 Python tests.

To reproduce the test run, use the .NET 9 SDK and a C compiler on Linux. Disabling Source Link's Git queries lets .NET SDK 9.0.124 build from a Git SHA-256 checkout.

```sh
EnableSourceControlManagerQueries=false dotnet test DotRuby.sln -c Release --logger trx
```
