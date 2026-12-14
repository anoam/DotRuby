# Benchmark report

DotRuby source snapshot `84a296089761c2bb02cfc2365db7ed078be56fab`, measured on December 14, 2026. Both suites use a Release build, .NET 9.0.23, and CRuby 3.3.5 on Linux x86-64 with an Intel Core i9-12900K.

The harness checks the output of both engines, discards two warm-up samples, and reports the median of five samples per engine and workload. The ratio is DotRuby elapsed time divided by CRuby elapsed time.

## Full process runs

Measures wall-clock time including startup. Generated statement workloads use 10,001 repetitions.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `startup` | 34.48 | 63.82 | 1.85× |
| `single_puts` | 32.30 | 70.52 | 2.18× |
| `require_source` | 34.86 | 70.48 | 2.02× |
| `local_copy` | 41.37 | 105.65 | 2.55× |
| `integer_add` | 44.52 | 146.74 | 3.30× |
| `string_literal` | 42.49 | 113.63 | 2.67× |
| `interpolation` | 50.07 | 166.37 | 3.32× |
| `growing_string` | 69.52 | 177.77 | 2.56× |

## Prepared scripts

Measures 20 executions per sample after one preparation. The workloads use 10,001 iterations per execution, with the growing-string workload capped at 4,000. The harness disables CRuby's YJIT for this suite.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `locals_while` | 2.40 | 22.93 | 9.54× |
| `require_cached_relative` | 169.73 | 560.16 | 3.30× |
| `integer_times` | 4.30 | 59.45 | 13.82× |
| `lambda_call` | 4.18 | 105.11 | 25.12× |
| `lambda_return` | 9.23 | 105.05 | 11.38× |
| `lambda_ensure` | 5.47 | 158.06 | 28.91× |
| `lambda_return_ensure` | 13.00 | 155.92 | 11.99× |
| `global_counter` | 3.85 | 34.90 | 9.07× |
| `symbol_interpolation` | 82.09 | 89.27 | 1.09× |
| `logical_negation` | 3.32 | 77.25 | 23.27× |
| `integer_parity` | 6.20 | 91.91 | 14.82× |
| `integer_divide` | 3.41 | 64.11 | 18.80× |
| `mixed_float_divide` | 3.91 | 67.18 | 17.16× |
| `big_integer_float_divide` | 4.66 | 142.25 | 30.55× |
| `integer_coerced_divide` | 16.09 | 217.97 | 13.55× |
| `float_coerced_divide` | 16.43 | 220.16 | 13.40× |
| `integer_power` | 69.53 | 282.12 | 4.06× |
| `integer_modular_power` | 193.53 | 844.59 | 4.36× |
| `array_append` | 61.24 | 196.89 | 3.22× |
| `nested_array_equality` | 54.17 | 183.18 | 3.38× |
| `multiple_assignment` | 3.63 | 41.36 | 11.38× |
| `array_splat` | 19.96 | 63.93 | 3.20× |
| `call_splat` | 4.78 | 187.19 | 39.14× |
| `hash_find_pattern` | 117.37 | 298.52 | 2.54× |
| `positional_parameters` | 11.89 | 177.90 | 14.96× |
| `keyword_parameters` | 5.93 | 167.44 | 28.23× |
| `range_case` | 9.19 | 114.41 | 12.45× |
| `conditional_assignment` | 4.70 | 30.21 | 6.42× |
| `hash_splat` | 22.39 | 161.89 | 7.23× |
| `ruby_yield` | 4.99 | 86.38 | 17.30× |
| `array_each` | 4.12 | 75.32 | 18.29× |
| `big_integer_add` | 13.23 | 114.38 | 8.65× |
| `instance_method` | 3.72 | 140.15 | 37.69× |
| `module_function_call` | 3.69 | 139.27 | 37.75× |
| `singleton_super` | 5.67 | 258.05 | 45.52× |
| `inherited_method` | 3.75 | 130.09 | 34.74× |
| `included_method` | 3.77 | 144.86 | 38.44× |
| `prepend_super` | 5.73 | 249.73 | 43.59× |
| `interpolation_loop` | 17.04 | 83.18 | 4.88× |
| `binary_retag` | 9.10 | 117.00 | 12.85× |
| `utf8_length` | 3.99 | 57.65 | 14.45× |
| `base64_pack` | 25.29 | 134.62 | 5.32× |
| `hash_element_update` | 6.59 | 116.30 | 17.64× |
| `base64_unpack1` | 17.92 | 217.82 | 12.15× |
| `base64_urlsafe_unpadded` | 63.60 | 371.65 | 5.84× |
| `string_append_loop` | 7.71 | 104.73 | 13.59× |
| `string_concat_loop` | 9.37 | 104.29 | 11.13× |
| `growing_string_loop` | 22.09 | 87.24 | 3.95× |

## Reproduce the measurements

Set `RUBY_BIN` to the CRuby 3.3.5 executable. Disabling Source Link's Git queries lets .NET SDK 9.0.124 build from a Git SHA-256 checkout.

```sh
export EnableSourceControlManagerQueries=false
./benchmark.sh --samples 5 --statements 10001
./benchmark.sh --prepared 20 --samples 5 --statements 10001
```
