using System.Numerics;

namespace DotRuby.Interpreter;

/// <summary>A prepared Ruby program. Treat node arrays as read-only and replace nodes to rewrite the plan.</summary>
public sealed record ExecutionPlan(ExecutionPlan.Expression Body, int LocalCount)
{
    public abstract record Expression;
    public sealed record LocalRead(LocalSlot Slot) : Expression;
    public sealed record LocalCopy(LocalSlot Destination, LocalSlot Source) : Expression;
    public sealed record LocalMultiWrite(int Offset, LocalSlot[] Targets, Expression Value) : Expression;
    public sealed record LocalWrite(LocalSlot Slot, Expression Value) : Expression;
    public sealed record LocalOperatorWrite(int Offset, string? Name, LocalSlot Slot, Expression Value) : Expression;
    public sealed record ConstantRead(int Offset, string Name, bool Qualified, Expression? Namespace) : Expression;
    public sealed record ConstantWrite(string Name, Expression Value) : Expression;
    public sealed record ClassDeclaration(ConstantRead Target, Expression? Superclass, Expression Body, int LocalCount) : Expression;
    public sealed record ModuleDeclaration(ConstantRead Target, Expression Body, int LocalCount) : Expression;
    public sealed record SingletonClassDeclaration(int Offset, Expression Target, Expression Body, int LocalCount) : Expression;
    public sealed record SuperCall(int Offset, Expression[]? Arguments) : Expression;
    public sealed record MethodDefinition(string Name, Expression Body, int LocalCount, PositionalParameters Parameters) : Expression;
    public sealed record PositionalParameters(LocalSlot[] Required, DefaultParameter[] Optional,
        bool HasRest, LocalSlot? Rest, LocalSlot[] Post, KeywordParameter[] Keywords,
        bool HasKeywordRest, LocalSlot? KeywordRest, bool RejectKeywords);
    public sealed record KeywordParameter(string Name, LocalSlot Slot, Expression? Default);
    public sealed record DefaultParameter(LocalSlot Slot, Expression Value);
    public sealed record InstanceVariableRead(string Name) : Expression;
    public sealed record InstanceVariableWrite(int Offset, string Name, Expression Value) : Expression;
    public sealed record Logical(Expression Left, Expression Right, bool Or) : Expression;
    public sealed record Case(int Offset, Expression? Subject, WhenClause[] Clauses, Expression Else) : Expression;
    public sealed record WhenClause(WhenCondition[] Conditions, Expression Body);
    public sealed record WhenCondition(Expression Value, bool Splat);
    public sealed record PatternCase(int Offset, Expression Subject, PatternClause[] Clauses, Expression? Else) : Expression;
    public sealed record PatternClause(Pattern Pattern, Expression? Guard, bool Negated, Expression Body);
    public abstract record Pattern;
    public sealed record ValuePattern(Expression Value) : Pattern;
    public sealed record BindingPattern(LocalSlot Slot, Pattern? Inner = null) : Pattern;
    public sealed record EitherPattern(Pattern Left, Pattern Right) : Pattern;
    public sealed record SequencePattern(Expression? Type, Pattern[] Required, Pattern? Rest, Pattern[] Post) : Pattern;
    public sealed record FindPattern(Expression? Type, Pattern Left, Pattern[] Required, Pattern Right) : Pattern;
    public sealed record HashPattern(Expression? Type, HashPatternEntry[] Entries, Pattern? Rest, bool Exact) : Pattern;
    public sealed record HashPatternEntry(Expression Key, Pattern Value);
    public sealed record HashLiteral(HashEntry[] Entries, bool Keywords = false) : Expression;
    public sealed record HashEntry(Expression? Key, Expression Value, int Offset);
    public sealed record IgnorePattern : Pattern;
    public sealed record Defined(Expression Value) : Expression;
    public sealed record ConditionalLoop(Expression Predicate, Expression Body, bool Until, bool BodyFirst) : Expression;
    public sealed record Conditional(Expression Predicate, Expression Body, Expression Alternative, bool Negated) : Expression;
    public sealed record LoopControl(LoopAction Action, Expression[] Arguments) : Expression;
    public sealed record Yield(int Offset, Expression[] Arguments) : Expression;
    public sealed record MethodReturn(Expression[] Arguments) : Expression;
    public sealed record Retry : Expression;
    public sealed record GlobalRead(string Name) : Expression;
    public sealed record GlobalWrite(string Name, Expression Value) : Expression
    {
        public int Offset { get; init; } = -1;
    }
    public sealed record CurrentError : Expression;
    public sealed record ProtectedBody(Expression Body, RescueClause[] Rescues, Expression? Else, Expression? Ensure) : Expression;
    public sealed record RescueClause(Expression[] Types, LocalSlot? Target, Expression Body);
    public sealed record SymbolLiteral(string Name) : Expression;
    public sealed record Statements(Expression[] Body) : Expression;
    public sealed record InterpolatedString(Expression[] Parts, bool Symbol = false) : Expression
    {
        public RubyEncodingKind Encoding { get; init; } = RubyEncodingKind.Utf8;
    }
    public sealed record Call(int Offset, string? Name, bool SafeNavigation, bool AllowsPrivate, bool VariableCall,
        Expression? Receiver, Expression[] Arguments, BlockPlan? Block) : Expression
    {
        public bool AttributeWrite { get; init; }
    }
    public sealed record ForLoop(int Offset, LocalSlot Target, Expression Collection, Expression Body) : Expression;
    public sealed record RangeLiteral(int Offset, Expression Start, Expression End, bool ExcludesEnd) : Expression;
    public sealed record ArraySplat(int Offset, Expression Value) : Expression;
    public sealed record ArrayExpression(Expression[] Elements) : Expression;
    public sealed record BlockPlan(Expression Body, int LocalCount, LocalSlot[] Parameters);
    public sealed record LambdaPlan(Expression Body, int LocalCount, LocalSlot[] Parameters) : Expression;
    // Preserve the public optimizer contract for ordinary valid UTF-8 text.
    public sealed record StringLiteral(string Value) : Expression;
    public sealed record EncodedStringLiteral(ReadOnlyMemory<byte> Bytes, RubyEncodingKind Encoding) : Expression;
    public sealed record SmallIntegerLiteral(long Value) : Expression;
    public sealed record IntegerLiteral(BigInteger Value) : Expression;
    public sealed record FloatLiteral(double Value) : Expression;
    internal sealed record RationalLiteral(BigInteger Numerator, BigInteger Denominator) : Expression;
    internal sealed record ImaginaryLiteral(Expression Numeric) : Expression;
    public sealed record Intrinsic(IntrinsicValue Value) : Expression;
    public sealed record Unsupported(int Offset, string Message) : Expression;

    public enum IntrinsicValue { Self, Nil, True, False }

    public enum LoopAction { Break, Next, Redo }

    public readonly record struct LocalSlot(int Depth, int Index);
}

/// <summary>Optional transformer for the interpreter's typed execution plan.</summary>
public interface IPlanOptimizer
{
    // Bump this version whenever the plan shape or its execution semantics change incompatibly.
    public const int CurrentContractVersion = 3;

    int ContractVersion { get; }

    ExecutionPlan Optimize(ExecutionPlan plan);
}
