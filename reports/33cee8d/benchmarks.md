# Benchmark report

DotRuby source snapshot `33cee8d9593b3377ae4a4a1c7171813bf1531931`, measured on December 18, 2026. Both suites use a Release build, .NET 9.0.23, and CRuby 3.3.5 on Linux x86-64 with an Intel Core i9-12900K.

The harness checks the output of both engines, discards two warm-up samples, and reports the median of five samples per engine and workload. The ratio is DotRuby elapsed time divided by CRuby elapsed time.

## Full process runs

Measures wall-clock time including startup. Generated statement workloads use 10,001 repetitions.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `startup` | 30.70 | 60.86 | 1.98× |
| `single_puts` | 32.27 | 68.79 | 2.13× |
| `require_source` | 34.87 | 71.78 | 2.06× |
| `local_copy` | 39.08 | 108.03 | 2.76× |
| `integer_add` | 41.42 | 145.53 | 3.51× |
| `string_literal` | 42.72 | 114.99 | 2.69× |
| `interpolation` | 52.82 | 163.54 | 3.10× |
| `growing_string` | 68.52 | 177.06 | 2.58× |

## Prepared scripts

Measures 20 executions per sample after one preparation. The workloads use 10,001 iterations per execution, with the growing-string workload capped at 4,000. The harness disables CRuby's YJIT for this suite.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `locals_while` | 2.33 | 22.17 | 9.52× |
| `require_cached_relative` | 165.38 | 547.16 | 3.31× |
| `integer_times` | 4.21 | 58.95 | 13.99× |
| `lambda_call` | 4.04 | 105.30 | 26.04× |
| `lambda_return` | 9.02 | 105.61 | 11.71× |
| `lambda_ensure` | 5.40 | 156.54 | 28.99× |
| `lambda_return_ensure` | 12.55 | 154.47 | 12.30× |
| `global_counter` | 3.78 | 33.21 | 8.78× |
| `symbol_interpolation` | 77.73 | 84.98 | 1.09× |
| `logical_negation` | 3.17 | 74.71 | 23.53× |
| `integer_parity` | 5.98 | 88.44 | 14.78× |
| `integer_divide` | 3.39 | 64.75 | 19.08× |
| `mixed_float_divide` | 3.77 | 63.87 | 16.95× |
| `big_integer_float_divide` | 4.59 | 138.51 | 30.14× |
| `integer_coerced_divide` | 15.76 | 215.34 | 13.66× |
| `float_coerced_divide` | 15.93 | 248.56 | 15.61× |
| `integer_power` | 67.19 | 270.28 | 4.02× |
| `integer_modular_power` | 185.72 | 830.44 | 4.47× |
| `array_append` | 58.75 | 186.78 | 3.18× |
| `nested_array_equality` | 52.20 | 181.59 | 3.48× |
| `multiple_assignment` | 3.51 | 46.33 | 13.19× |
| `array_splat` | 19.45 | 61.20 | 3.15× |
| `call_splat` | 4.62 | 187.72 | 40.65× |
| `hash_find_pattern` | 112.25 | 298.05 | 2.66× |
| `positional_parameters` | 11.52 | 169.62 | 14.72× |
| `keyword_parameters` | 5.89 | 163.93 | 27.85× |
| `range_case` | 9.02 | 111.28 | 12.33× |
| `conditional_assignment` | 4.57 | 29.45 | 6.45× |
| `hash_splat` | 21.97 | 163.16 | 7.43× |
| `ruby_yield` | 4.86 | 83.76 | 17.25× |
| `array_each` | 4.07 | 73.04 | 17.95× |
| `big_integer_add` | 12.80 | 108.73 | 8.50× |
| `instance_method` | 3.78 | 139.82 | 36.99× |
| `module_function_call` | 3.58 | 136.70 | 38.20× |
| `singleton_super` | 5.63 | 245.00 | 43.53× |
| `inherited_method` | 3.67 | 131.89 | 35.98× |
| `included_method` | 3.71 | 140.62 | 37.91× |
| `prepend_super` | 5.56 | 244.70 | 44.04× |
| `interpolation_loop` | 16.39 | 81.70 | 4.99× |
| `binary_retag` | 8.98 | 110.58 | 12.31× |
| `utf8_length` | 3.88 | 53.91 | 13.88× |
| `base64_pack` | 24.75 | 128.64 | 5.20× |
| `hash_element_update` | 6.50 | 119.78 | 18.42× |
| `base64_unpack1` | 17.27 | 214.67 | 12.43× |
| `base64_urlsafe_unpadded` | 62.08 | 364.42 | 5.87× |
| `string_append_loop` | 7.42 | 102.23 | 13.77× |
| `string_concat_loop` | 9.18 | 101.91 | 11.11× |
| `growing_string_loop` | 21.06 | 82.70 | 3.93× |

## Reproduce the measurements

Set `RUBY_BIN` to the CRuby 3.3.5 executable. Disabling Source Link's Git queries lets .NET SDK 9.0.124 build from a Git SHA-256 checkout.

```sh
export EnableSourceControlManagerQueries=false
./benchmark.sh --samples 5 --statements 10001
./benchmark.sh --prepared 20 --samples 5 --statements 10001
```
