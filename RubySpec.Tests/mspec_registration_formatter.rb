require 'json'

# Loaded by vendored MSpec through --format.  It emits a line protocol so the
# Python orchestrator can retain MSpec's ordinary stdout separately.
class CUSTOM_MSPEC_FORMATTER
  PREFIX = "DOTRUBY_MSPEC_EVENT "

  def initialize(_output)
    @owner = ENV.fetch('DOTRUBY_MSPEC_OWNER')
    @root = File.expand_path(ENV.fetch('DOTRUBY_MSPEC_ROOT'))
    @ordinals = Hash.new(0)
    @runnable = 0
    @pending = 0
    @errors = 0
  end

  def register
    MSpec.register :before, self
    MSpec.register :exception, self
    MSpec.register :finish, self
  end

  def before(state)
    description = state.description
    @ordinals[description] += 1
    location = state.example&.source_location
    state.example ? @runnable += 1 : @pending += 1
    emit(type: 'example', owner_file: @owner, full_description: description,
         ordinal: @ordinals[description], body_present: !state.example.nil?,
         registration_kind: state.example.nil? ? 'pending' : 'runnable',
         body: body(location))
  end

  def exception(exception)
    @errors += 1
    phase = exception.description.to_s.start_with?('An exception occurred during: loading ') ? 'load' : 'registration'
    emit(type: "#{phase}_error", owner_file: @owner,
         error: { phase: phase, class: exception.exception.class.name,
                  message: exception.exception.message, location: source_location(exception.exception) })
  end

  def finish
    emit(type: 'complete', owner_file: @owner,
         registration_counts: { runnable_examples: @runnable, pending_examples: @pending, errors: @errors })
  end

  private

  def body(location)
    return nil unless location
    { path: relative(location[0]), line: location[1], column: nil }
  end

  def source_location(error)
    location = error.backtrace_locations&.first
    return nil unless location
    { path: relative(location.absolute_path || location.path), line: location.lineno, column: nil }
  end

  def relative(path)
    expanded = File.expand_path(path)
    return expanded.delete_prefix(@root + '/') if expanded.start_with?(@root + '/')
    path
  end

  def emit(event)
    STDOUT.puts "#{PREFIX}#{JSON.generate(event)}"
    STDOUT.flush
  end
end
