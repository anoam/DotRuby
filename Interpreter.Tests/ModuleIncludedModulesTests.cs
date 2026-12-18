using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ModuleIncludedModulesTests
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

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("dispatch", """
            module Hook
              class << self
                def ==(other)
                  raise
                end
              end
            end
            module Outer
              prepend Hook
              class << self
                def ancestors
                  raise
                end
                def included_modules
                  puts :wrapper
                  super()
                end
              end
            end
            items = Outer.included_modules { raise }
            puts items.class, items.first.equal?(Hook), items.equal?(Outer.included_modules)
            begin
              Object.included_modules(:bad) { raise }
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            """, """
            wrapper
            wrapper
            Array
            true
            false
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            """ + "\n"),
        ("order", """
            module Shared
            end
            module Nested
              include Shared
            end
            module Wrapper
            end
            class Parent
              include Nested
            end
            class Child < Parent
              include Shared
              prepend Shared
            end
            snapshot = Child.included_modules
            puts snapshot.inspect, Shared.included_modules.inspect
            Nested.prepend(Wrapper)
            Nested.prepend(Wrapper)
            puts Nested.included_modules.inspect, Child.included_modules.inspect
            puts snapshot.inspect
            snapshot.clear
            puts Child.included_modules.inspect
            """, """
            [Shared, Nested, Shared, Kernel]
            []
            [Wrapper, Shared]
            [Shared, Wrapper, Nested, Shared, Kernel]
            [Shared, Nested, Shared, Kernel]
            [Shared, Wrapper, Nested, Shared, Kernel]
            """ + "\n")
    ];
}
