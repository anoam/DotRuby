require 'json'
require 'prism'

Dir.chdir(__dir__)
files = File.readlines('selection.txt', chomp: true)
versions = JSON.parse(File.read('releases.json')).keys
cases = []

def bignum_before_each(node, origin)
  return unless node.is_a?(Prism::CallNode) && node.name == :before

  arguments = node.arguments&.arguments
  block = node.block
  unless node.receiver.nil? && arguments&.length == 1 && arguments.first.is_a?(Prism::SymbolNode) && arguments.first.unescaped == 'each' &&
      block.is_a?(Prism::BlockNode) && block.parameters.nil? && block.body&.body&.length == 1
    raise "#{origin}:#{node.location.start_line}: unsupported before hook"
  end

  write = block.body.body.first
  value = write.value if write.is_a?(Prism::InstanceVariableWriteNode)
  call_arguments = value.arguments&.arguments if value.is_a?(Prism::CallNode)
  unless write.is_a?(Prism::InstanceVariableWriteNode) && write.name == :@bignum &&
      value.is_a?(Prism::CallNode) && value.receiver.nil? && value.name == :bignum_value && value.block.nil? &&
      call_arguments&.length == 1 && call_arguments.first.is_a?(Prism::IntegerNode)
    raise "#{origin}:#{node.location.start_line}: unsupported before(:each) body"
  end

  block.body.slice
end

def examples(statements, groups = [], hooks = [], bignum_hooks: false, origin: nil, &visit)
  bignum_context = bignum_hooks && groups.include?('bignum')
  if bignum_hooks
    statements.body.each do |node|
      next unless node.is_a?(Prism::CallNode) && [:before, :after, :around].include?(node.name)
      next if bignum_context && node.name == :before

      raise "#{origin}:#{node.location.start_line}: unsupported #{node.name} hook"
    end
  end
  local_hooks = bignum_context ? statements.body.filter_map { |node| bignum_before_each(node, origin) } : []
  statements.body.each do |node|
    next unless node.is_a?(Prism::CallNode) && node.block.is_a?(Prism::BlockNode)

    case node.name
    when :describe, :context, :it
      label = node.arguments.arguments.first.unescaped
      path = groups + [label]
      if node.name == :it
        visit.call(path, node.block, hooks + local_hooks)
      else
        examples(node.block.body, path, hooks + local_hooks, bignum_hooks: bignum_hooks, origin: origin, &visit)
      end
    end
  end
end

def render(statement)
  if statement.is_a?(Prism::CallNode)
    receiver = statement.receiver
    if [:==, :<, :>].include?(statement.name) && receiver.is_a?(Prism::CallNode) &&
        receiver.name == :should && receiver.arguments.nil?
      return boolean_check(receiver.receiver, statement.name, statement.arguments.arguments.fetch(0).slice)
    end
    if statement.name == :should
      matcher = statement.arguments&.arguments&.fetch(0)
      case matcher&.name
      when :be_true, :be_false, :be_nil, :eql
        expected = {be_true: 'true', be_false: 'false', be_nil: 'nil'}[matcher.name]
        expected ||= matcher.arguments.arguments.fetch(0).slice
        return boolean_check(receiver, :==, expected)
      end
    end
  end
  raise "Unsupported assertion at line #{statement.location.start_line}" if statement.slice.match?(/\.should\b/)

  [statement.slice, false]
end

def boolean_check(actual, operator, expected)
  ["puts(((begin\n#{actual.slice}\nend) #{operator} (#{expected})).class)", true]
end

def expected_error(statement)
  return unless statement.is_a?(Prism::CallNode) && statement.name == :should
  matcher = statement.arguments&.arguments&.fetch(0)
  return unless matcher.is_a?(Prism::CallNode) && matcher.name == :raise_error

  type, pattern = matcher.arguments.arguments
  raise 'Unsupported error matcher' if pattern && !pattern.is_a?(Prism::RegularExpressionNode)
  raise 'Expected a lambda around the error expression' unless statement.receiver.is_a?(Prism::LambdaNode)

  [statement.receiver.body.slice, type.slice, pattern&.unescaped]
end

def with_bignum_fixture(source)
  return source unless source.match?(/\bbignum_value\b/)

  # MSpec defines this fixture as 2**64 + plus.
  "def bignum_value(plus = 0); 18446744073709551616 + plus; end\n" + source
end

def base64_setup(statements)
  helper, require_base64, group, *extra = statements.body
  unless helper&.slice == "require_relative '../../spec_helper'" &&
      require_base64&.slice == "require 'base64'" && extra.empty? &&
      group.is_a?(Prism::CallNode) && group.receiver.nil? && group.name == :describe &&
      group.block.is_a?(Prism::BlockNode) && group.block.body&.body&.all? { |node|
        node.is_a?(Prism::CallNode) && node.receiver.nil? && node.name == :it &&
          node.block.is_a?(Prism::BlockNode)
      }
    raise 'Unsupported Base64 spec structure'
  end

  require_base64.slice
end

versions.each do |version|
  files.each do |file|
    result = Prism.parse_file("Upstream/#{version}/#{file}")
    raise result.errors.map(&:message).join("\n") unless result.success?

    bignum_hooks = file == 'core/integer/divide_spec.rb'
    setup = file.start_with?('library/base64/') ? base64_setup(result.value.statements) : nil
    ordinals = Hash.new(0)
    examples(result.value.statements, bignum_hooks: bignum_hooks, origin: "#{version}/#{file}") do |groups, block, hooks|
      unless setup
        # These groups use MSpec fixtures/hooks or numeric matchers outside this adapter.
        next if groups.any? { |name| name.include?('flip-flop') || name.include?('syntactically') }
        next if block.slice.match?(/\b(?:mock|ScratchPad|be_close|Rational)\b/)
        if block.slice.match?(/@bignum\b/)
          next unless bignum_hooks && groups.include?('bignum')
          raise "#{version}/#{file}:#{block.location.start_line}: @bignum without a supported before hook" if hooks.empty?
        end
        next if file.end_with?('/pow_spec.rb') && !groups.include?('two arguments are passed')
      end

      statements = block.body.body
      id = "#{file} | #{groups.join(' / ')}"
      metadata = {exampleDescription: groups.join(' '), exampleLine: block.location.start_line}
      if setup
        ordinal = ordinals[metadata[:exampleDescription]] += 1
        id += " (example #{ordinal})" if ordinal > 1
        metadata.merge!(setupSource: setup, registrationOrdinal: ordinal)
      end
      errors = statements.map { |statement| expected_error(statement) }
      if errors.all?
        errors.each_with_index do |(source, error_class, error_pattern), index|
          # Syntax-error specs use eval to defer parsing. Run the same source through Prepare.
          if error_class == 'SyntaxError'
            expression = Prism.parse(source).value.statements.body.first
            if expression.is_a?(Prism::CallNode) && expression.name == :eval
              source = expression.arguments.arguments.fetch(0).unescaped
            end
          end
          case_id = errors.one? ? id : "#{id} (assertion #{index + 1})"
          source = with_bignum_fixture((hooks + [source]).join("\n"))
          entry = {version: version, id: case_id, line: statements[index].location.start_line, source: source,
                   checks: 0, errorClass: error_class, errorPattern: error_pattern, **metadata}
          entry[:assertionIndex] = index + 1 if errors.length > 1
          cases << entry
        end
      elsif errors.none?
        rendered = statements.map { |statement| render(statement) }
        checks = rendered.count { |_, assertion| assertion }
        raise "No assertions in #{file}:#{block.location.start_line}" if checks.zero?
        source = (hooks + rendered.map(&:first)).join("\n")
        source = with_bignum_fixture(source)
        cases << {version: version, id: id, line: block.location.start_line, source: source, checks: checks, **metadata}
      else
        raise 'Unsupported mix of value and exception assertions'
      end
    rescue StandardError => e
      abort "#{version}/#{file}:#{block.location.start_line}: #{e.message}"
    end
  end
end

duplicates = cases.group_by { |entry| entry.values_at(:version, :id) }.select { |_, entries| entries.size > 1 }
abort "Duplicate RubySpec examples: #{duplicates.keys}" unless duplicates.empty?
File.write('Cases.json', JSON.pretty_generate(cases) + "\n")
