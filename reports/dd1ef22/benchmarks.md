# Benchmark report

DotRuby source snapshot `dd1ef226627b77f78764d7ba205379d496393870`, measured on December 25, 2026. Both suites use a Release build, .NET 9.0.23, and CRuby 3.3.5 on Linux x86-64 with an Intel Core i9-12900K.

The harness checks the output of both engines, discards two warm-up samples, and reports the median of five samples per engine and workload. The ratio is DotRuby elapsed time divided by CRuby elapsed time.

## Full process runs

Measures wall-clock time including startup. Generated statement workloads use 10,001 repetitions.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `startup` | 37.91 | 79.47 | 2.10× |
| `single_puts` | 34.20 | 84.01 | 2.46× |
| `require_source` | 41.61 | 87.16 | 2.09× |
| `local_copy` | 42.39 | 129.76 | 3.06× |
| `integer_add` | 45.79 | 168.52 | 3.68× |
| `string_literal` | 44.58 | 128.98 | 2.89× |
| `interpolation` | 55.39 | 198.41 | 3.58× |
| `growing_string` | 74.75 | 222.00 | 2.97× |

## Prepared scripts

Measures 20 executions per sample after one preparation. The workloads use 10,001 iterations per execution, with the growing-string workload capped at 4,000. The harness disables CRuby's YJIT for this suite.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `locals_while` | 2.40 | 24.33 | 10.14× |
| `require_cached_relative` | 173.51 | 1011.55 | 5.83× |
| `integer_times` | 4.33 | 63.12 | 14.56× |
| `lambda_call` | 4.18 | 113.16 | 27.06× |
| `lambda_return` | 9.26 | 112.26 | 12.12× |
| `lambda_ensure` | 5.54 | 172.42 | 31.12× |
| `lambda_return_ensure` | 13.05 | 169.97 | 13.03× |
| `global_counter` | 3.88 | 35.61 | 9.18× |
| `symbol_interpolation` | 84.57 | 95.08 | 1.12× |
| `logical_negation` | 3.33 | 84.34 | 25.34× |
| `integer_parity` | 6.11 | 98.10 | 16.05× |
| `integer_divide` | 3.43 | 71.43 | 20.81× |
| `mixed_float_divide` | 3.98 | 73.76 | 18.52× |
| `big_integer_float_divide` | 4.68 | 152.62 | 32.59× |
| `integer_coerced_divide` | 16.36 | 249.48 | 15.25× |
| `float_coerced_divide` | 16.66 | 274.63 | 16.48× |
| `integer_power` | 70.57 | 296.59 | 4.20× |
| `integer_modular_power` | 195.07 | 868.47 | 4.45× |
| `array_append` | 62.02 | 208.30 | 3.36× |
| `nested_array_equality` | 53.67 | 180.48 | 3.36× |
| `multiple_assignment` | 3.57 | 43.95 | 12.32× |
| `array_splat` | 19.97 | 68.62 | 3.44× |
| `call_splat` | 4.84 | 204.91 | 42.34× |
| `hash_find_pattern` | 118.59 | 301.42 | 2.54× |
| `positional_parameters` | 12.05 | 186.32 | 15.46× |
| `keyword_parameters` | 5.98 | 178.19 | 29.81× |
| `range_case` | 9.24 | 132.66 | 14.35× |
| `conditional_assignment` | 4.69 | 30.95 | 6.60× |
| `hash_splat` | 22.62 | 167.75 | 7.42× |
| `ruby_yield` | 5.08 | 90.19 | 17.76× |
| `array_each` | 4.10 | 80.28 | 19.58× |
| `big_integer_add` | 13.38 | 127.39 | 9.52× |
| `instance_method` | 3.84 | 175.98 | 45.88× |
| `module_function_call` | 3.75 | 153.70 | 41.03× |
| `singleton_super` | 5.70 | 328.13 | 57.53× |
| `inherited_method` | 3.83 | 163.89 | 42.84× |
| `included_method` | 3.87 | 182.70 | 47.19× |
| `prepend_super` | 5.74 | 330.43 | 57.54× |
| `interpolation_loop` | 17.14 | 91.52 | 5.34× |
| `binary_retag` | 9.26 | 121.85 | 13.16× |
| `utf8_length` | 4.00 | 60.60 | 15.13× |
| `base64_pack` | 25.30 | 142.89 | 5.65× |
| `hash_element_update` | 6.38 | 150.38 | 23.56× |
| `base64_unpack1` | 17.98 | 236.22 | 13.14× |
| `base64_urlsafe_unpadded` | 65.17 | 383.55 | 5.89× |
| `string_append_loop` | 7.76 | 113.49 | 14.62× |
| `string_concat_loop` | 9.47 | 113.46 | 11.98× |
| `growing_string_loop` | 26.41 | 103.43 | 3.92× |

## Reproduce the measurements

Set `RUBY_BIN` to the CRuby 3.3.5 executable. Disabling Source Link's Git queries lets .NET SDK 9.0.124 build from a Git SHA-256 checkout.

```sh
export EnableSourceControlManagerQueries=false
./benchmark.sh --samples 5 --statements 10001
./benchmark.sh --prepared 20 --samples 5 --statements 10001
```
