# Benchmark report

DotRuby source snapshot `4fb9335fcb1a5b0ac8f7ed7e92b1ae95dd1e65c6`, measured on December 4, 2026. Both suites use a Release build, .NET 9.0.23, and CRuby 3.3.5 on Linux x86-64 with an Intel Core i9-12900K.

The harness checks the output of both engines, discards two warm-up samples, and reports the median of five samples per engine and workload. The ratio is DotRuby elapsed time divided by CRuby elapsed time.

## Full process runs

Measures wall-clock time including startup. Generated statement workloads use 10,001 repetitions.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `startup` | 31.59 | 60.26 | 1.91× |
| `single_puts` | 33.80 | 62.14 | 1.84× |
| `require_source` | 33.50 | 65.74 | 1.96× |
| `local_copy` | 39.74 | 99.83 | 2.51× |
| `integer_add` | 45.47 | 142.03 | 3.12× |
| `string_literal` | 42.67 | 108.57 | 2.54× |
| `interpolation` | 51.05 | 160.18 | 3.14× |
| `growing_string` | 64.87 | 176.32 | 2.72× |

## Prepared scripts

Measures 20 executions per sample after one preparation. The workloads use 10,001 iterations per execution, with the growing-string workload capped at 4,000. The harness disables CRuby's YJIT for this suite.

| Workload | CRuby (ms) | DotRuby (ms) | DotRuby / CRuby |
| --- | ---: | ---: | ---: |
| `locals_while` | 2.43 | 23.02 | 9.48× |
| `require_cached_relative` | 172.94 | 571.61 | 3.31× |
| `integer_times` | 4.32 | 53.59 | 12.42× |
| `lambda_call` | 4.21 | 96.04 | 22.80× |
| `lambda_return` | 9.28 | 97.47 | 10.51× |
| `lambda_ensure` | 5.54 | 146.42 | 26.41× |
| `lambda_return_ensure` | 12.94 | 143.24 | 11.07× |
| `global_counter` | 3.87 | 35.07 | 9.06× |
| `symbol_interpolation` | 82.11 | 76.84 | 0.94× |
| `logical_negation` | 3.31 | 73.32 | 22.12× |
| `integer_parity` | 6.19 | 85.10 | 13.75× |
| `integer_divide` | 3.44 | 64.18 | 18.64× |
| `mixed_float_divide` | 3.94 | 64.75 | 16.42× |
| `big_integer_float_divide` | 4.55 | 143.91 | 31.61× |
| `integer_coerced_divide` | 16.32 | 212.28 | 13.01× |
| `float_coerced_divide` | 16.40 | 204.41 | 12.47× |
| `integer_power` | 68.81 | 280.95 | 4.08× |
| `integer_modular_power` | 190.76 | 845.40 | 4.43× |
| `array_append` | 60.92 | 179.79 | 2.95× |
| `nested_array_equality` | 54.71 | 181.17 | 3.31× |
| `multiple_assignment` | 3.58 | 40.98 | 11.45× |
| `array_splat` | 19.85 | 63.05 | 3.18× |
| `call_splat` | 4.83 | 166.60 | 34.49× |
| `hash_find_pattern` | 117.22 | 295.81 | 2.52× |
| `positional_parameters` | 11.97 | 151.61 | 12.67× |
| `keyword_parameters` | 5.98 | 143.72 | 24.04× |
| `range_case` | 9.24 | 66.14 | 7.16× |
| `conditional_assignment` | 4.70 | 28.53 | 6.07× |
| `hash_splat` | 22.44 | 155.01 | 6.91× |
| `ruby_yield` | 5.00 | 80.10 | 16.00× |
| `array_each` | 4.09 | 69.95 | 17.09× |
| `big_integer_add` | 13.22 | 108.56 | 8.21× |
| `instance_method` | 3.78 | 129.86 | 34.37× |
| `module_function_call` | 3.67 | 132.67 | 36.18× |
| `singleton_super` | 5.71 | 230.74 | 40.42× |
| `inherited_method` | 3.83 | 116.94 | 30.57× |
| `included_method` | 3.77 | 132.90 | 35.23× |
| `prepend_super` | 5.81 | 224.75 | 38.70× |
| `interpolation_loop` | 16.70 | 69.09 | 4.14× |
| `binary_retag` | 9.28 | 111.60 | 12.03× |
| `utf8_length` | 3.99 | 55.32 | 13.88× |
| `base64_pack` | 25.05 | 130.09 | 5.19× |
| `hash_element_update` | 6.64 | 109.60 | 16.50× |
| `base64_unpack1` | 17.89 | 215.41 | 12.04× |
| `base64_urlsafe_unpadded` | 64.91 | 370.07 | 5.70× |
| `string_append_loop` | 7.69 | 100.26 | 13.04× |
| `string_concat_loop` | 9.46 | 101.72 | 10.75× |
| `growing_string_loop` | 21.61 | 84.95 | 3.93× |

## Reproduce the measurements

Set `RUBY_BIN` to the CRuby 3.3.5 executable.

```sh
./benchmark.sh --samples 5 --statements 10001
./benchmark.sh --prepared 20 --samples 5 --statements 10001
```
