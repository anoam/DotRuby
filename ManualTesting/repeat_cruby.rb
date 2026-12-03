times_flag, path = ARGV
unless ARGV.length == 2 && times_flag.match?(/\A--times=[0-9]+\z/)
  warn "Usage: ruby repeat_cruby.rb --times=N <script.rb>"
  exit 2
end

times = times_flag.delete_prefix("--times=").to_i
unless times.between?(1, 2_147_483_647)
  warn "--times must be a positive 32-bit integer"
  exit 2
end

ARGV.clear
$PROGRAM_NAME = path
now = -> { Process.clock_gettime(Process::CLOCK_MONOTONIC, :nanosecond) }

start = now.call
source = File.read(path, encoding: Encoding::UTF_8)
read = now.call - start

start = now.call
script = RubyVM::InstructionSequence.compile(source, path, File.expand_path(path))
prepare = now.call - start

start = now.call
times.times { script.eval }
$stdout.flush
execution = now.call - start

warn format("runs=%d read_ms=%.3f prepare_ms=%.3f execution_ms=%.3f per_run_ms=%.6f",
            times, read / 1e6, prepare / 1e6, execution / 1e6, execution / 1e6 / times)
