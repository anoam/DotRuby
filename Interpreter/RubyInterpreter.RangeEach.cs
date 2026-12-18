namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each", [], RubyMethodEnumeratorSize.RangeSize);

        var range = (RubyRange)receiver.Reference!;
        var start = range.Start;
        var end = range.End;
        if (start.IsInteger && (end.IsInteger || end.Reference == nil))
        {
            YieldRangeIntegers(start, end, range.ExcludesEnd, block);
            return receiver;
        }

        if (start.Reference is RubySymbol symbol && (end.Reference == nil || end.Reference is RubySymbol))
        {
            var last = end.Reference is RubySymbol endSymbol ? RangeSymbolName(endSymbol) : null;
            YieldRangeStrings(RangeSymbolName(symbol), last, range.ExcludesEnd, symbols: true, block);
            return receiver;
        }

        if (CheckRangeStringStart(start) is { } text)
        {
            var last = end.Reference == nil ? null : RequireRangeString(end);
            YieldRangeStrings(text, last, range.ExcludesEnd, symbols: false, block);
            return receiver;
        }

        if (!RangeRespondsTo(start, "succ"))
            throw ClassTypeError(-1, $"can't iterate from {start.GetClass(integerClass).Name}");

        for (var current = start; ; current = InvokeEnumerableProtocol(current, "succ", [], null))
        {
            if (end.Reference == nil)
            {
                block([current]);
                continue;
            }

            var result = InvokeEnumerableProtocol(current, "<=>", [end], null);
            if (result.Reference == nil)
                break;
            var comparison = ArrayComparisonSign(result, current, end);
            if (comparison > 0 || (comparison == 0 && range.ExcludesEnd))
                break;
            block([current]);
            if (comparison == 0)
                break;
        }
        return receiver;
    }

    private bool RangeRespondsTo(RubyValue receiver, string name, bool initializeArityError = false)
    {
        var symbol = (RubyValue)InternSymbol(name);
        var method = GetLookupClass(receiver).FindMethod("respond_to?");
        // rb_respond_to gives an override just the Symbol and uses basic
        // lookup when respond_to? is missing.
        return IsTruthy(method is { } hook && !hook.Method.HasSameImplementation(defaultRespondTo)
            ? InvokeProtocolHook(hook, receiver, [symbol], initializeArityError)
            : RespondToName(receiver, name, nil, initializeArityError));
    }

    private void YieldRangeIntegers(RubyValue current, RubyValue end, bool excludesEnd, RubyBlock block)
    {
        if (current.IsSmallInteger && end.IsSmallInteger)
        {
            var limit = end.SmallInteger + (excludesEnd ? 0 : 1);
            for (var value = current.SmallInteger; value < limit; value++)
                block([RubyValue.FromInteger(value, integerClass)]);
            return;
        }

        var endless = end.Reference == nil;
        while (true)
        {
            var comparison = endless ? -1 : RubyInteger.Compare(current, end);
            if (comparison > 0 || (comparison == 0 && excludesEnd))
                return;
            // A Bignum begin must be yielded as the original object.
            block([current]);
            if (comparison == 0)
                return;
            current = NextInteger(current);
        }
    }

    private RubyValue IntegerSuccessor(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        arguments.IsEmpty ? NextInteger(receiver) : throw ArgumentError(arguments.Length, "0");

    private RubyValue NextInteger(RubyValue value) => value.IsSmallInteger
        ? RubyValue.FromInteger(value.SmallInteger + 1, integerClass)
        : RubyValue.FromInteger(value.Integer + 1, integerClass);
}
