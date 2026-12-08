# Benchmark report

DotRuby source snapshot `04de149b6e9e01286b559e2029187c3ab17a43b1`, measured on December 8, 2026. Both suites use a Release build, .NET 9.0.23, and CRuby 3.3.5 on Linux x86-64 with an Intel Core i9-12900K.

The harness checks the output of both engines, discards two warm-up samples, and reports the median of five samples per engine and workload. The ratio is DotRuby elapsed time divided by CRuby elapsed time.

## Full process runs

Measures wall-clock time including startup. Generated statement workloads use 10,001 repetitions.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `startup` | 33.68 | 61.44 | 1.82× |
| `single_puts` | 38.08 | 65.09 | 1.71× |
| `require_source` | 35.54 | 70.58 | 1.99× |
| `local_copy` | 39.32 | 99.85 | 2.54× |
| `integer_add` | 43.33 | 141.05 | 3.26× |
| `string_literal` | 43.62 | 113.83 | 2.61× |
| `interpolation` | 58.50 | 158.15 | 2.70× |
| `growing_string` | 72.00 | 171.47 | 2.38× |

## Prepared scripts

Measures 20 executions per sample after one preparation. The workloads use 10,001 iterations per execution, with the growing-string workload capped at 4,000. The harness disables CRuby's YJIT for this suite.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `locals_while` | 2.37 | 22.11 | 9.34× |
| `require_cached_relative` | 165.90 | 543.84 | 3.28× |
| `integer_times` | 4.27 | 56.47 | 13.23× |
| `lambda_call` | 4.13 | 100.39 | 24.29× |
| `lambda_return` | 8.94 | 100.61 | 11.26× |
| `lambda_ensure` | 5.35 | 153.22 | 28.63× |
| `lambda_return_ensure` | 12.65 | 150.82 | 11.93× |
| `global_counter` | 3.80 | 33.37 | 8.79× |
| `symbol_interpolation` | 79.08 | 84.50 | 1.07× |
| `logical_negation` | 3.26 | 72.05 | 22.10× |
| `integer_parity` | 6.03 | 84.48 | 14.02× |
| `integer_divide` | 3.38 | 61.89 | 18.30× |
| `mixed_float_divide` | 3.84 | 63.15 | 16.43× |
| `big_integer_float_divide` | 4.50 | 137.77 | 30.60× |
| `integer_coerced_divide` | 15.70 | 212.06 | 13.51× |
| `float_coerced_divide` | 15.98 | 208.57 | 13.05× |
| `integer_power` | 67.33 | 274.81 | 4.08× |
| `integer_modular_power` | 184.90 | 821.59 | 4.44× |
| `array_append` | 58.72 | 184.50 | 3.14× |
| `nested_array_equality` | 52.97 | 183.23 | 3.46× |
| `multiple_assignment` | 3.46 | 40.82 | 11.80× |
| `array_splat` | 19.35 | 59.66 | 3.08× |
| `call_splat` | 4.82 | 186.79 | 38.72× |
| `hash_find_pattern` | 112.11 | 296.15 | 2.64× |
| `positional_parameters` | 11.57 | 174.01 | 15.03× |
| `keyword_parameters` | 5.78 | 158.26 | 27.39× |
| `range_case` | 8.95 | 110.53 | 12.34× |
| `conditional_assignment` | 4.51 | 27.37 | 6.07× |
| `hash_splat` | 21.82 | 156.04 | 7.15× |
| `ruby_yield` | 4.90 | 81.35 | 16.60× |
| `array_each` | 4.02 | 73.63 | 18.32× |
| `big_integer_add` | 12.78 | 108.69 | 8.51× |
| `instance_method` | 3.66 | 136.13 | 37.15× |
| `module_function_call` | 3.68 | 135.43 | 36.78× |
| `singleton_super` | 5.47 | 239.46 | 43.75× |
| `inherited_method` | 3.67 | 121.79 | 33.21× |
| `included_method` | 3.65 | 138.37 | 37.92× |
| `prepend_super` | 5.62 | 234.99 | 41.84× |
| `interpolation_loop` | 16.43 | 77.07 | 4.69× |
| `binary_retag` | 8.96 | 108.82 | 12.15× |
| `utf8_length` | 3.94 | 52.62 | 13.35× |
| `base64_pack` | 25.23 | 125.64 | 4.98× |
| `hash_element_update` | 6.47 | 114.05 | 17.62× |
| `base64_unpack1` | 17.61 | 208.57 | 11.84× |
| `base64_urlsafe_unpadded` | 61.90 | 362.71 | 5.86× |
| `string_append_loop` | 7.52 | 99.80 | 13.27× |
| `string_concat_loop` | 9.08 | 98.18 | 10.81× |
| `growing_string_loop` | 20.75 | 82.16 | 3.96× |

## Reproduce the measurements

Set `RUBY_BIN` to the CRuby 3.3.5 executable. Disabling Source Link's Git queries lets .NET SDK 9.0.124 build from a Git SHA-256 checkout.

```sh
export EnableSourceControlManagerQueries=false
./benchmark.sh --samples 5 --statements 10001
./benchmark.sh --prepared 20 --samples 5 --statements 10001
```
