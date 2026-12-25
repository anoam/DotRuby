using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class InstanceVariableMutationTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingNamePreservesClrMetadata(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var setup = runtime.PrepareBytecode("$subject = Object.new", useJson: json);
        var receiver = setup.Execute();
        using var remove = runtime.PrepareBytecode("$subject.remove_instance_variable(:@missing)", useJson: json);
        var error = Assert.IsType<RubyNameError>(Assert.Throws<RubyRaisedException>(() => remove.Execute()).Error);
        Assert.Equal("instance variable @missing not defined", error.Message);
        Assert.Equal("@missing", error.Name);
        Assert.Same(receiver, error.Receiver);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("storage", """
          class IvarMutationBase
            @item = :class_item
            def snapshot
              [@item, defined?(@item)]
            end
            def lexical_write(value)
              @item = value
            end
          end
          class IvarMutationChild < IvarMutationBase
          end
          class IvarMutationName
            def initialize(target)
              @target = target
            end
            def to_str
              @target.lexical_write(:inner)
              "@item"
            end
            private :to_str
          end
          object = IvarMutationChild.new
          marker = []
          puts [object.instance_variable_set(IvarMutationName.new(object), marker, **{}).equal?(marker),
                object.instance_variable_get(:@item).equal?(marker), object.snapshot[0].equal?(marker)].inspect
          puts [object.remove_instance_variable(IvarMutationName.new(object)) { raise "not run" },
                object.snapshot].inspect
          object.lexical_write(nil)
          puts [object.instance_variable_defined?("@item"), object.remove_instance_variable(:@item),
                object.instance_variable_defined?(:@item)].inspect
          puts [IvarMutationBase.remove_instance_variable(:@item),
                IvarMutationChild.instance_variable_defined?(:@item)].inspect
          """, """
          [true, true, true]
          [:inner, [nil, nil]]
          [true, nil, false]
          [:class_item, false]
          """ + "\n"),
        ("name-metadata-and-frozen-order", """
          class IvarMutationName
            def initialize(name)
              @name = name
            end
            def to_str
              puts :converting
              @name
            end
            private :to_str
          end
          subject = Object.new
          begin
            subject.remove_instance_variable(:@missing)
          rescue NameError => error
            puts [error.name.equal?(:@missing), error.receiver.equal?(subject), error.message].inspect
          end
          text = String.new("@missing")
          begin
            subject.remove_instance_variable(IvarMutationName.new(text))
          rescue NameError => error
            puts [error.name.equal?(text), error.receiver.equal?(subject), error.message].inspect
            text << "_later"
            puts error.message
          end
          frozen_text = "frozen".freeze
          begin
            frozen_text.remove_instance_variable(IvarMutationName.new("@bad!"))
          rescue NameError => error
            puts [error.name, error.receiver.equal?(frozen_text), error.message].inspect
          end
          begin
            frozen_text.instance_variable_set(IvarMutationName.new("@valid"), nil)
          rescue FrozenError => error
            puts [error.class, error.message].inspect
          end
          begin
            frozen_text.remove_instance_variable(:@valid)
          rescue FrozenError => error
            puts error.class
          end
          begin
            frozen_text.instance_variable_set(IvarMutationName.new("@valid"))
          rescue ArgumentError => error
            puts error.message
          end
          """, """
          [true, true, "instance variable @missing not defined"]
          converting
          [true, true, "instance variable @missing not defined"]
          instance variable @missing_later not defined
          converting
          ["@bad!", true, "`@bad!' is not allowed as an instance variable name"]
          converting
          [FrozenError, "can't modify frozen String: \"frozen\""]
          FrozenError
          wrong number of arguments (given 1, expected 2)
          """ + "\n"),
        ("encoded-lexical-slots", """
          # encoding: ASCII-8BIT
          class EncodedMutation
            def lexical_set
              @é ||= 47
              @é += 2
            end
            def lexical_get
              [@é, defined?(@é)]
            end
          end
          obj = EncodedMutation.new
          obj.lexical_set
          binary = "@é"
          utf8 = "@\u00e9"
          binary_byte = "@\xff".b
          obj.instance_variable_set(utf8, :utf8)
          obj.instance_variable_set(binary_byte, :binary_byte)
          obj.instance_variable_set("@ascii".b, nil)
          puts [obj.lexical_get, obj.instance_variable_get(binary), obj.instance_variable_get(utf8),
                obj.instance_variable_get(binary_byte), obj.instance_variable_defined?("@ascii")].inspect
          puts [obj.remove_instance_variable(binary), obj.lexical_get, obj.instance_variable_get(utf8),
                obj.remove_instance_variable(binary_byte), obj.remove_instance_variable("@ascii")].inspect
          """, """
          [[49, "instance-variable"], 49, :utf8, :binary_byte, true]
          [49, [nil, nil], :utf8, :binary_byte, nil]
          """ + "\n"),
        ("encoded-symbol-slots", """
          # encoding: ASCII-8BIT
          obj = Object.new
          binary = :@ŋ
          utf8 = :"@\u014b"
          high_byte = :"@\xff"
          puts [binary.to_s.encoding.name, utf8.to_s.encoding.name, binary.equal?(utf8),
                binary.to_s.bytes == utf8.to_s.bytes, high_byte.to_s.bytes].inspect
          obj.instance_variable_set(binary, :binary)
          obj.instance_variable_set(utf8, :utf8)
          obj.instance_variable_set(high_byte, :high_byte)
          puts [obj.instance_variable_get("@ŋ"), obj.instance_variable_get("@\u014b"),
                obj.remove_instance_variable(high_byte), obj.remove_instance_variable(binary)].inspect
          begin
            obj.remove_instance_variable(binary)
          rescue NameError => error
            puts [error.name.equal?(binary), error.name.to_s.encoding.name, error.receiver.equal?(obj)].inspect
          end
          segment = "ŋ"
          dynamic = :"@fresh_#{segment}"
          :@known_ŋ if false
          known = :"@known_#{segment}"
          [dynamic, known].each do |symbol|
            begin
              obj.remove_instance_variable(symbol)
            rescue NameError => error
              puts [error.name.class, error.name.equal?(symbol), error.name.to_s.encoding.name].inspect
            end
          end
          obj.instance_variable_set(dynamic, :promoted)
          puts obj.remove_instance_variable(dynamic)
          begin
            obj.remove_instance_variable(dynamic)
          rescue NameError => error
            puts [error.name.class, error.name.equal?(dynamic), error.name.to_s.encoding.name].inspect
          end
          """, """
          ["ASCII-8BIT", "UTF-8", false, true, [64, 255]]
          [:binary, :utf8, :high_byte, :binary]
          [true, "ASCII-8BIT", true]
          [String, false, "ASCII-8BIT"]
          [Symbol, true, "ASCII-8BIT"]
          promoted
          [Symbol, true, "ASCII-8BIT"]
          """ + "\n"),
    ];
}
