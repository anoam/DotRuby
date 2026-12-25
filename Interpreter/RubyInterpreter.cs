using System.Runtime.CompilerServices;
using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // Coercion can recursively redispatch into Integer#/ or Float#/. Keep a
    // recoverable Ruby boundary ahead of the CLR's non-recoverable stack overflow.
    private const int MaximumCoercionDepth = 128;
    private readonly IPlanOptimizer? optimizer;
    private readonly bool optimizeRootLambdaExits;
    private readonly Dictionary<string, RubyValue> globals = new(StringComparer.Ordinal);
    private readonly RubyStringClass stringClass;
    private readonly RubyMethod nativeStringFreeze;
    private readonly RubyClass encodingClass;
    private readonly RubyClass encodingCompatibilityErrorClass;
    private readonly RubyClass encodingErrorClass;
    private readonly RubyEncoding utf8Encoding;
    private readonly RubyEncoding usAsciiEncoding;
    private readonly RubyEncoding binaryEncoding;
    private readonly RubyClass integerClass;
    private readonly RubyClass floatClass;
    private readonly RubyClass rationalClass;
    private readonly RubyClass complexClass;
    private readonly RubyClass arrayClass;
    private readonly RubyModule warningModule;
    private readonly RubyModule mathModule;
    private readonly RubyClass hashClass;
    private readonly RubyHash.KeyMethods hashKeyMethods;
    private readonly RubyClass enumeratorClass;
    private readonly RubyClass rangeClass;
    private readonly RubyClass procClass;
    private readonly RubyClass bindingClass;
    private readonly RubyClass noMatchingPatternKeyErrorClass;
    private readonly RubyClass classClass;
    private readonly RubyClass moduleClass;
    private readonly RubyClass objectClass;
    private readonly RubyModule nativeComparisonKernel;
    private readonly RubyClass typeErrorClass;
    private readonly RubyClass nameErrorClass;
    private readonly RubyClass noMethodErrorClass;
    private readonly RubyClass syntaxErrorClass;
    private readonly RubyClass loadErrorClass;
    private readonly RubyClass frozenErrorClass;
    private readonly RubyClass exceptionClass;
    private readonly RubyClass noMatchingPatternErrorClass;
    private readonly RubyClass standardErrorClass;
    private readonly RubyClass runtimeErrorClass;
    private readonly RubyClass argumentErrorClass;
    private readonly RubyClass rangeErrorClass;
    private readonly RubyClass indexErrorClass;
    private readonly RubyClass keyErrorClass;
    private readonly RubyClass floatDomainErrorClass;
    private readonly RubyClass mathDomainErrorClass;
    private readonly RubyClass zeroDivisionErrorClass;
    private readonly RubyClass localJumpErrorClass;
    private readonly RubyClass uncaughtThrowErrorClass;
    private readonly RubyClass systemStackErrorClass;
    private readonly RubyClass symbolClass;
    private readonly HashSet<string> staticIdentifiers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RubySymbol> symbols = new(StringComparer.Ordinal);
    private readonly RubyObject nil;
    private readonly RubyObject rubyTrue;
    private readonly RubyObject rubyFalse;
    private readonly RubyObject main;
    private readonly RubyArray loadPath;
    private readonly RubyArray loadedFeatures;
    private readonly Dictionary<string, string> loadingFeatures = new(StringComparer.Ordinal);
    private int coercionDepth;

    internal RubyClass IntegerClass => integerClass;
    internal RubyClass FloatClass => floatClass;

    public RubyInterpreter(TextWriter output) : this(output, optimizer: null, options: null)
    {
    }

    public RubyInterpreter(TextWriter output, IPlanOptimizer? optimizer) : this(output, optimizer, options: null)
    {
    }

    public RubyInterpreter(TextWriter output, IPlanOptimizer? optimizer, RubyInterpreterOptions? options)
    {
        if (optimizer is not null && optimizer.ContractVersion != IPlanOptimizer.CurrentContractVersion)
            throw new InvalidDataException($"Plan optimizer contract version {optimizer.ContractVersion} is incompatible. " +
                $"Expected version {IPlanOptimizer.CurrentContractVersion}.");

        this.optimizer = optimizer;
        optimizeRootLambdaExits = options?.OptimizeRootLambdaExits ??
            Environment.GetEnvironmentVariable("DOTRUBY_OPTIMIZE_ROOT_LAMBDA_EXITS") != "0";

        var (classType, moduleType, rootObjectClass) = RubyClass.CreateClassHierarchy();
        classClass = classType;
        moduleClass = moduleType;
        objectClass = rootObjectClass;

        encodingClass = new RubyClass("Encoding", classClass, objectClass);
        utf8Encoding = new RubyEncoding(encodingClass, RubyEncodingKind.Utf8, "UTF-8");
        usAsciiEncoding = new RubyEncoding(encodingClass, RubyEncodingKind.UsAscii, "US-ASCII");
        binaryEncoding = new RubyEncoding(encodingClass, RubyEncodingKind.Ascii8Bit, "ASCII-8BIT");
        stringClass = new RubyStringClass(classClass, objectClass, utf8Encoding, usAsciiEncoding, binaryEncoding);
        // CRuby's native record separator is a stable frozen US-ASCII String.
        // Keep it per runtime; subsequent assignments retain the supplied reference.
        globals["$/"] = new RubyString(stringClass, usAsciiEncoding, "\n").Snapshot(frozen: true);
        var nilClass = new RubyNilClass(classClass, objectClass, stringClass, ArgumentError);
        nil = new RubyObject(nilClass);
        rubyTrue = new RubyObject(new RubyBooleanClass(classClass, objectClass, stringClass, ArgumentError, value: true));
        rubyFalse = new RubyObject(new RubyBooleanClass(classClass, objectClass, stringClass, ArgumentError, value: false));
        var numericClass = new RubyClass("Numeric", classClass, objectClass);
        var comparable = new RubyModule("Comparable", moduleClass);
        var enumerable = new RubyModule("Enumerable", moduleClass);
        enumerable.DefineMethod("find", new RubyMethod(false, (receiver, arguments, block) =>
            EnumerableFind(receiver, arguments, block, "find"), preserveKeywords: true));
        enumerable.DefineMethod("detect", new RubyMethod(false, (receiver, arguments, block) =>
            EnumerableFind(receiver, arguments, block, "detect"), preserveKeywords: true));
        enumerable.DefineMethod("find_index", new RubyMethod(false, EnumerableFindIndex));
        var enumerableMembership = new RubyMethod(false, EnumerableMembership);
        enumerable.DefineMethod("include?", enumerableMembership);
        enumerable.DefineMethod("member?", enumerableMembership);
        enumerable.DefineMethod("all?", new RubyMethod(false, (receiver, arguments, block, _, source, _) =>
            EnumerablePredicate(receiver, arguments, block, source, EnumerablePredicateKind.All)));
        enumerable.DefineMethod("any?", new RubyMethod(false, (receiver, arguments, block, _, source, _) =>
            EnumerablePredicate(receiver, arguments, block, source, EnumerablePredicateKind.Any)));
        enumerable.DefineMethod("one?", new RubyMethod(false, (receiver, arguments, block, _, source, _) =>
            EnumerablePredicate(receiver, arguments, block, source, EnumerablePredicateKind.One)));
        enumerable.DefineMethod("none?", new RubyMethod(false, (receiver, arguments, block, _, source, _) =>
            EnumerablePredicate(receiver, arguments, block, source, EnumerablePredicateKind.None)));
        enumerable.DefineMethod("map", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableMap(receiver, arguments, block, "map")));
        enumerable.DefineMethod("collect", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableMap(receiver, arguments, block, "collect")));
        enumerable.DefineMethod("select", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableSelect(receiver, arguments, block, "select")));
        enumerable.DefineMethod("find_all", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableSelect(receiver, arguments, block, "find_all")));
        enumerable.DefineMethod("filter", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableSelect(receiver, arguments, block, "filter")));
        enumerable.DefineMethod("filter_map", new RubyMethod(false, EnumerableFilterMap));
        enumerable.DefineMethod("flat_map", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableFlatMap(receiver, arguments, block, "flat_map")));
        enumerable.DefineMethod("collect_concat", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableFlatMap(receiver, arguments, block, "collect_concat")));
        enumerable.DefineMethod("reject", new RubyMethod(false, EnumerableReject));
        enumerable.DefineMethod("grep", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableGrep(receiver, arguments, block, match: true)));
        enumerable.DefineMethod("grep_v", new RubyMethod(false,
            (receiver, arguments, block) => EnumerableGrep(receiver, arguments, block, match: false)));
        enumerable.DefineMethod("first", new RubyMethod(false, EnumerableFirst));
        enumerable.DefineMethod("take", new RubyMethod(false, EnumerableTake));
        enumerable.DefineMethod("take_while", new RubyMethod(false, EnumerableTakeWhile));
        enumerable.DefineMethod("drop", new RubyMethod(false, EnumerableDrop));
        enumerable.DefineMethod("drop_while", new RubyMethod(false, EnumerableDropWhile));
        enumerable.DefineMethod("compact", new RubyMethod(false, EnumerableCompact));
        enumerable.DefineMethod("uniq", new RubyMethod(false, EnumerableUniq));
        enumerable.DefineMethod("partition", new RubyMethod(false, EnumerablePartition));
        enumerable.DefineMethod("group_by", new RubyMethod(false, EnumerableGroupBy));
        enumerable.DefineMethod("tally", new RubyMethod(false, EnumerableTally));
        enumerable.DefineMethod("to_a", new RubyMethod(false, EnumerableToArray, preserveKeywords: true));
        enumerable.DefineMethod("entries", new RubyMethod(false, EnumerableToArray, preserveKeywords: true));
        enumerable.DefineMethod("reverse_each", new RubyMethod(false, EnumerableReverseEach, preserveKeywords: true));
        enumerable.DefineMethod("each_slice", new RubyMethod(false, EnumerableEachSlice, preserveKeywords: true));
        enumerable.DefineMethod("each_cons", new RubyMethod(false, EnumerableEachCons, preserveKeywords: true));
        enumerable.DefineMethod("cycle", new RubyMethod(false, EnumerableCycle, preserveKeywords: true));
        enumerable.DefineMethod("to_h", new RubyMethod(false, EnumerableToHash));
        enumerable.DefineMethod("each_entry", new RubyMethod(false, EnumerableEachEntry, preserveKeywords: true));
        enumerable.DefineMethod("each_with_index", new RubyMethod(false, EnumerableEachWithIndex, preserveKeywords: true));
        enumerable.DefineMethod("each_with_object", new RubyMethod(false, EnumerableEachWithObject, preserveKeywords: true));
        enumerable.DefineMethod("count", new RubyMethod(false, EnumerableCount));
        enumerable.DefineMethod("inject", new RubyMethod(false, EnumerableInject));
        enumerable.DefineMethod("reduce", new RubyMethod(false, EnumerableInject));
        enumerable.DefineMethod("sort", new RubyMethod(false, EnumerableSort));
        enumerable.DefineMethod("sort_by", new RubyMethod(false, EnumerableSortBy));
        enumerable.DefineMethod("min_by", new RubyMethod(false, EnumerableMinBy, preserveKeywords: true));
        enumerable.DefineMethod("minmax_by", new RubyMethod(false, EnumerableMinMaxBy));
        enumerable.DefineMethod("max_by", new RubyMethod(false, EnumerableMaxBy, preserveKeywords: true));
        enumerable.DefineMethod("min", new RubyMethod(false, EnumerableMin));
        enumerable.DefineMethod("max", new RubyMethod(false, EnumerableMax));
        enumerable.DefineMethod("minmax", new RubyMethod(false, EnumerableMinMax));
        comparable.DefineMethod("==", new RubyMethod(false, ComparableEqual) { Arity = 1 });
        comparable.DefineMethod(">", new RubyMethod(false, (receiver, arguments) =>
            ComparableRelation(receiver, arguments, greater: true)));
        comparable.DefineMethod("<", new RubyMethod(false, (receiver, arguments) =>
            ComparableRelation(receiver, arguments, greater: false)));
        numericClass.Include(comparable);
        stringClass.Include(comparable);
        numericClass.DefineMethod("eql?", new RubyMethod(false, NumericEql) { Arity = 1 });
        numericClass.DefineMethod("coerce", new RubyMethod(false, NumericCoerce));
        numericClass.DefineMethod("+@", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? receiver : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        numericClass.DefineMethod("infinite?", new RubyMethod(false, (_, arguments) =>
            arguments.IsEmpty ? nil : throw ArgumentError(arguments.Length, "0")));
        numericClass.DefineMethod("finite?", new RubyMethod(false, (_, _) => rubyTrue)
            { Arity = 0, FixedArityError = FixedArgumentError });
        numericClass.DefineMethod("real", new RubyMethod(false, (receiver, _) => receiver)
            { Arity = 0, FixedArityError = FixedArgumentError });
        numericClass.DefineMethod("real?", new RubyMethod(false, (_, _) => rubyTrue)
            { Arity = 0, FixedArityError = FixedArgumentError });
        var conjugate = new RubyMethod(false, (receiver, _) => receiver)
            { Arity = 0, FixedArityError = FixedArgumentError };
        numericClass.DefineMethod("conjugate", conjugate);
        numericClass.DefineMethod("conj", conjugate);
        numericClass.DefineMethod("integer?", new RubyMethod(false, (_, arguments) =>
            arguments.IsEmpty ? rubyFalse : throw ArgumentError(arguments.Length, "0")) { Arity = 0 });
        var integerType = new RubyIntegerClass(classClass, numericClass, IntegerToString, rubyTrue, rubyFalse);
        integerClass = integerType;
        numericClass.DefineMethod("zero?", new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? Boolean(NativeEqual(receiver, RubyValue.FromInteger(0, integerClass)))
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        numericClass.DefineMethod("nonzero?", new RubyMethod(false, NumericNonzero) { Arity = 0 });
        numericClass.DefineMethod("positive?", new RubyMethod(false, NumericPositive) { Arity = 0 });
        numericClass.DefineMethod("negative?", new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? Boolean(NumericIsNegative(receiver))
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        var imaginary = new RubyMethod(false, (_, _) => RubyValue.FromInteger(0, integerClass))
            { Arity = 0, FixedArityError = FixedArgumentError };
        numericClass.DefineMethod("imaginary", imaginary);
        numericClass.DefineMethod("imag", imaginary);
        integerClass.DefineMethod("integer?", new RubyMethod(false, (_, arguments) =>
            arguments.IsEmpty ? rubyTrue : throw ArgumentError(arguments.Length, "0")) { Arity = 0 });
        integerClass.DefineMethod("zero?", new RubyMethod(false, (receiver, _) =>
            Boolean(receiver.IsSmallInteger ? receiver.SmallInteger == 0 : receiver.Integer.IsZero))
            { Arity = 0, FixedArityError = FixedArgumentError });
        var floatType = new RubyFloatClass(classClass, numericClass, stringClass, rubyTrue, rubyFalse);
        floatClass = floatType;
        rationalClass = new RubyClass("Rational", classClass, numericClass);
        complexClass = new RubyClass("Complex", classClass, numericClass) { SupportsOrdinaryAllocation = false };
        arrayClass = new RubyArrayClass(classClass, objectClass);
        var rectangular = new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? new RubyArray(arrayClass, [receiver, RubyValue.FromInteger(0, integerClass)])
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 };
        numericClass.DefineMethod("rectangular", rectangular);
        numericClass.DefineMethod("rect", rectangular);
        numericClass.DefineMethod("polar", new RubyMethod(false, NumericPolar) { Arity = 0 });
        var numericArgument = new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? NumericArgument(receiver)
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 };
        numericClass.DefineMethod("arg", numericArgument);
        numericClass.DefineMethod("angle", numericArgument);
        numericClass.DefineMethod("phase", numericArgument);
        var floatArgument = new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? FloatArgument(receiver)
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 };
        floatClass.DefineMethod("arg", floatArgument);
        floatClass.DefineMethod("angle", floatArgument);
        floatClass.DefineMethod("phase", floatArgument);
        arrayClass.Include(enumerable);
        DefineTryConvert(arrayClass, "to_ary", static value => value.Reference is RubyArray);
        nativeArrayEach = new RubyMethod(false, ArrayEach);
        arrayClass.DefineMethod("each", nativeArrayEach);
        arrayClass.DefineMethod("each_index", new RubyMethod(false, ArrayEachIndex));
        arrayClass.DefineMethod("reverse_each", new RubyMethod(false, ArrayReverseEach));
        arrayDigMethod = new RubyMethod(false, ArrayDig);
        arrayClass.DefineMethod("dig", arrayDigMethod);
        arrayClass.DefineMethod("at", new RubyMethod(false, ArrayAt));
        arrayClass.DefineMethod("to_a", new RubyMethod(false, ArrayToA));
        arrayClass.DefineMethod("to_ary", new RubyMethod(false, ArrayToAry));
        arrayClass.DefineMethod("to_h", new RubyMethod(false, ArrayToH));
        arrayClass.DefineMethod("bsearch", new RubyMethod(false, ArrayBsearch));
        arrayClass.DefineMethod("bsearch_index", new RubyMethod(false, ArrayBsearchIndex));
        arrayClass.DefineMethod("product", new RubyMethod(false, ArrayProduct));
        arrayClass.DefineMethod("combination", new RubyMethod(false, ArrayCombination));
        arrayClass.DefineMethod("repeated_combination", new RubyMethod(false, ArrayRepeatedCombination));
        arrayClass.DefineMethod("permutation", new RubyMethod(false, ArrayPermutation));
        arrayClass.DefineMethod("repeated_permutation", new RubyMethod(false, ArrayRepeatedPermutation));
        arrayClass.DefineMethod("cycle", new RubyMethod(false, ArrayCycle));
        nativeArrayMin = new RubyMethod(false, ArrayMin);
        arrayClass.DefineMethod("min", nativeArrayMin);
        nativeArrayMax = new RubyMethod(false, ArrayMax);
        arrayClass.DefineMethod("max", nativeArrayMax);
        arrayClass.DefineMethod("minmax", new RubyMethod(false, ArrayMinMax));
        arrayClass.DefineMethod("sort", new RubyMethod(false, ArraySort));
        arrayClass.DefineMethod("sort!", new RubyMethod(false, ArraySortBang));
        arrayClass.DefineMethod("sort_by!", new RubyMethod(false, ArraySortByBang));
        arrayClass.DefineMethod("sum", new RubyMethod(false, ArraySum));
        arrayClass.DefineMethod("map", new RubyMethod(false,
            (receiver, arguments, block) => ArrayMap(receiver, arguments, block, "map")));
        arrayClass.DefineMethod("collect", new RubyMethod(false,
            (receiver, arguments, block) => ArrayMap(receiver, arguments, block, "collect")));
        arrayClass.DefineMethod("map!", new RubyMethod(false,
            (receiver, arguments, block) => ArrayMapBang(receiver, arguments, block, "map!")));
        arrayClass.DefineMethod("collect!", new RubyMethod(false,
            (receiver, arguments, block) => ArrayMapBang(receiver, arguments, block, "collect!")));
        arrayClass.DefineMethod("select", new RubyMethod(false,
            (receiver, arguments, block) => ArraySelect(receiver, arguments, block, "select")));
        arrayClass.DefineMethod("filter", new RubyMethod(false,
            (receiver, arguments, block) => ArraySelect(receiver, arguments, block, "filter")));
        arrayClass.DefineMethod("select!", new RubyMethod(false,
            (receiver, arguments, block) => ArraySelectBang(receiver, arguments, block, "select!")));
        arrayClass.DefineMethod("filter!", new RubyMethod(false,
            (receiver, arguments, block) => ArraySelectBang(receiver, arguments, block, "filter!")));
        arrayClass.DefineMethod("reject", new RubyMethod(false, ArrayReject));
        arrayClass.DefineMethod("reject!", new RubyMethod(false, ArrayRejectBang));
        arrayClass.DefineMethod("keep_if", new RubyMethod(false,
            (receiver, arguments, block) => ArrayKeepDeleteIf(receiver, arguments, block, "keep_if", keep: true)));
        arrayClass.DefineMethod("delete_if", new RubyMethod(false,
            (receiver, arguments, block) => ArrayKeepDeleteIf(receiver, arguments, block, "delete_if", keep: false)));
        arrayClass.DefineMethod("take_while", new RubyMethod(false, ArrayTakeWhile));
        arrayClass.DefineMethod("drop_while", new RubyMethod(false, ArrayDropWhile));
        arrayClass.DefineMethod("any?", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayAny(receiver, arguments, block, sourceContext)));
        arrayClass.DefineMethod("all?", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayAll(receiver, arguments, block, sourceContext)));
        arrayClass.DefineMethod("none?", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayNone(receiver, arguments, block, sourceContext)));
        arrayClass.DefineMethod("one?", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayOne(receiver, arguments, block, sourceContext)));
        arrayClass.DefineMethod("count", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayCount(receiver, arguments, block, sourceContext)));
        arrayClass.DefineMethod("index", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayIndex(receiver, arguments, block, sourceContext, "index", false)));
        arrayClass.DefineMethod("find_index", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayIndex(receiver, arguments, block, sourceContext, "find_index", false)));
        arrayClass.DefineMethod("rindex", new RubyMethod(false,
            (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
                ArrayIndex(receiver, arguments, block, sourceContext, "rindex", true)));
        arrayClass.DefineMethod("==", new RubyMethod(false, ArrayEquals));
        arrayClass.DefineMethod("eql?", new RubyMethod(false, ArrayEql) { Arity = 1 });
        arrayClass.DefineMethod("<=>", new RubyMethod(false, ArrayCompare));
        arrayClass.DefineMethod("<<", new RubyMethod(false, ArrayAppend));
        arrayClass.DefineMethod("push", new RubyMethod(false, ArrayPush));
        arrayClass.DefineMethod("unshift", new RubyMethod(false, ArrayUnshift));
        arrayClass.DefineMethod("insert", new RubyMethod(false, ArrayInsert));
        arrayClass.DefineMethod("pop", new RubyMethod(false, ArrayPop));
        arrayClass.DefineMethod("shift", new RubyMethod(false, ArrayShift));
        arrayClass.DefineMethod("concat", new RubyMethod(false, ArrayConcat));
        arrayClass.DefineMethod("+", new RubyMethod(false, ArrayPlus));
        arrayClass.DefineMethod("*", new RubyMethod(false, ArrayMultiply));
        arrayClass.DefineMethod("reverse", new RubyMethod(false, ArrayReverse));
        arrayClass.DefineMethod("reverse!", new RubyMethod(false, ArrayReverseBang));
        arrayClass.DefineMethod("rotate", new RubyMethod(false, ArrayRotate));
        arrayClass.DefineMethod("rotate!", new RubyMethod(false, ArrayRotateBang));
        arrayClass.DefineMethod("include?", new RubyMethod(false, ArrayIncludes));
        arrayClass.DefineMethod("assoc", new RubyMethod(false, ArrayAssoc));
        arrayClass.DefineMethod("rassoc", new RubyMethod(false, ArrayRassoc));
        arrayClass.DefineMethod("clear", new RubyMethod(false, ArrayClear));
        arrayClass.DefineMethod("replace", new RubyMethod(false, ArrayReplace));
        arrayClass.DefineMethod("fill", new RubyMethod(false, ArrayFill));
        arrayClass.DefineMethod("transpose", new RubyMethod(false, ArrayTranspose));
        arrayClass.DefineMethod("join", new RubyMethod(false, ArrayJoin));
        arrayClass.DefineMethod("delete", new RubyMethod(false, ArrayDelete));
        arrayClass.DefineMethod("fetch", new RubyMethod(false, ArrayFetch));
        arrayClass.DefineMethod("values_at", new RubyMethod(false, ArrayValuesAt));
        arrayClass.DefineMethod("delete_at", new RubyMethod(false, ArrayDeleteAt));
        arrayClass.DefineMethod("slice!", new RubyMethod(false, ArraySliceBang));
        arrayClass.DefineMethod("first", new RubyMethod(false, ArrayFirst));
        arrayClass.DefineMethod("last", new RubyMethod(false, ArrayLast));
        arrayClass.DefineMethod("take", new RubyMethod(false, ArrayTake));
        arrayClass.DefineMethod("drop", new RubyMethod(false, ArrayDrop));
        arrayClass.DefineMethod("flatten", new RubyMethod(false, ArrayFlatten));
        arrayClass.DefineMethod("flatten!", new RubyMethod(false, ArrayFlattenBang));
        arrayClass.DefineMethod("compact", new RubyMethod(false, ArrayCompact));
        arrayClass.DefineMethod("compact!", new RubyMethod(false, ArrayCompactBang));
        var arraySlice = new RubyMethod(false, ArraySlice);
        arrayClass.DefineMethod("[]", arraySlice);
        arrayClass.DefineMethod("slice", arraySlice);
        arrayClass.DefineMethod("[]=", new RubyMethod(false, ArrayElementWrite));
        arrayClass.DefineMethod("pack", new RubyMethod(false, PackBase64));
        var arrayLength = new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(((RubyArray)receiver.Reference!).Count, integerClass) : throw ArgumentError(arguments.Length, "0"));
        arrayClass.DefineMethod("length", arrayLength);
        arrayClass.DefineMethod("size", arrayLength);
        arrayClass.DefineMethod("empty?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyArray)receiver.Reference!).Count == 0) : throw ArgumentError(arguments.Length, "0")));
        InitializeStringOperations();
        stringClass.DefineMethod("initialize", new RubyMethod(true, InitializeString, preserveKeywords: true) { Arity = -1 });
        GetSingletonClass(stringClass, offset: -1).DefineMethod("new",
            new RubyMethod(false, NewString, preserveKeywords: true) { Arity = -1 });
        DefineTryConvert(stringClass, "to_str", static value => value.Reference is RubyString);
        nativeStringFreeze = new RubyMethod(false, StringFreeze) { Arity = 0 };
        stringClass.DefineMethod("freeze", nativeStringFreeze);
        stringClass.DefineMethod("unpack1", new RubyMethod(false, UnpackBase64));
        stringClass.DefineMethod("b", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? stringClass.Retag((RubyString)receiver.Reference!) : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("encoding", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? ((RubyString)receiver.Reference!).Encoding : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("bytesize", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(((RubyString)receiver.Reference!).ByteSize, integerClass) : throw ArgumentError(arguments.Length, "0")));
        var stringLength = new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(((RubyString)receiver.Reference!).Length, integerClass) : throw ArgumentError(arguments.Length, "0"));
        stringClass.DefineMethod("length", stringLength);
        stringClass.DefineMethod("size", stringLength);
        stringClass.DefineMethod("valid_encoding?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyString)receiver.Reference!).ValidEncoding) : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("ascii_only?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyString)receiver.Reference!).AsciiOnly) : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("empty?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyString)receiver.Reference!).IsEmpty) : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("bytes", new RubyMethod(false, StringBytes));
        stringClass.DefineMethod("each_byte", new RubyMethod(false, StringEachByte));
        stringClass.DefineMethod("each_char", new RubyMethod(false, StringEachChar));
        stringClass.DefineMethod("each_codepoint", new RubyMethod(false, StringEachCodepoint));
        stringClass.DefineMethod("codepoints", new RubyMethod(false, StringCodepoints));
        stringClass.DefineMethod("chars", new RubyMethod(false, StringChars));
        encodingClass.DefineMethod("name", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? stringClass.CreateAsciiString([], ((RubyEncoding)receiver.Reference!).Name) : throw ArgumentError(arguments.Length, "0")));
        loadPath = new RubyArray(arrayClass, (options?.LoadPaths ?? []).Select(path =>
            (RubyValue)new RubyString(stringClass, Path.GetFullPath(path))).ToArray());
        loadedFeatures = new RubyArray(arrayClass, []);
        globals["$LOAD_PATH"] = loadPath;
        globals["$:"] = loadPath;
        globals["$-I"] = loadPath;
        globals["$LOADED_FEATURES"] = loadedFeatures;
        globals["$\""] = loadedFeatures;
        rangeClass = new RubyClass("Range", classClass, objectClass);
        rangeClass.Include(enumerable);
        rangeClass.DefineMethod("==", new RubyMethod(false, (receiver, args) => RangeEquals(receiver, args, eql: false)) { Arity = 1 });
        rangeClass.DefineMethod("eql?", new RubyMethod(false, (receiver, args) => RangeEquals(receiver, args, eql: true)) { Arity = 1 });
        rangeClass.DefineMethod("===", new RubyMethod(false, (receiver, args) => RangeCovers(receiver, args, subranges: false)) { Arity = 1 });
        rangeClass.DefineMethod("cover?", new RubyMethod(false, (receiver, args) => RangeCovers(receiver, args, subranges: true)) { Arity = 1 });
        rangeClass.DefineMethod("overlap?", new RubyMethod(false, RangeOverlaps) { Arity = 1 });
        rangeClass.DefineMethod("include?", RangeMembershipMethod("include?"));
        rangeClass.DefineMethod("member?", RangeMembershipMethod("member?"));
        rangeClass.DefineMethod("to_s", new RubyMethod(false, RangeToString) { Arity = 0 });
        rangeClass.DefineMethod("inspect", new RubyMethod(false, RangeInspect) { Arity = 0 });
        rangeClass.DefineMethod("size", new RubyMethod(false, RangeSize));
        nativeRangeEach = new RubyMethod(false, RangeEach);
        rangeClass.DefineMethod("each", nativeRangeEach);
        rangeClass.DefineMethod("to_a", RangeToArrayMethod("to_a"));
        rangeClass.DefineMethod("entries", RangeToArrayMethod("entries"));
        rangeClass.DefineMethod("first", new RubyMethod(false, RangeFirst) { Arity = -1 });
        rangeClass.DefineMethod("last", new RubyMethod(false, RangeLast) { Arity = -1 });
        rangeClass.DefineMethod("count", new RubyMethod(false, RangeCount) { Arity = -1 });
        rangeClass.DefineMethod("min", new RubyMethod(false, RangeMin) { Arity = -1 });
        rangeClass.DefineMethod("max", new RubyMethod(false, RangeMax) { Arity = -1 });
        rangeClass.DefineMethod("minmax", new RubyMethod(false, RangeMinMax) { Arity = 0 });
        rangeClass.DefineMethod("begin", new RubyMethod(false, (receiver, args) => args.IsEmpty
            ? ((RubyRange)receiver.Reference!).Start : throw ArgumentError(args.Length, "0")));
        rangeClass.DefineMethod("end", new RubyMethod(false, (receiver, args) => args.IsEmpty
            ? ((RubyRange)receiver.Reference!).End : throw ArgumentError(args.Length, "0")));
        rangeClass.DefineMethod("exclude_end?", new RubyMethod(false, (receiver, args) => args.IsEmpty
            ? Boolean(((RubyRange)receiver.Reference!).ExcludesEnd) : throw ArgumentError(args.Length, "0")));
        rangeClass.DefineMethod("initialize", new RubyMethod(true, InitializeRange) { Arity = -1 });
        procClass = new RubyClass("Proc", classClass, objectClass);
        bindingClass = new RubyClass("Binding", classClass, objectClass) { SupportsOrdinaryAllocation = false };
        var procCall = new RubyMethod(false, (receiver, arguments) =>
            InvokeProc((RubyProc)receiver.Reference!, arguments));
        procClass.DefineMethod("call", procCall);
        procClass.DefineMethod("===", procCall);
        procClass.DefineMethod("eql?", new RubyMethod(false, ProcEql) { Arity = 1 });
        hashClass = new RubyClass("Hash", classClass, objectClass);
        hashKeyMethods = new(StringHashKeysEqual, UsesObjectKeyProtocol, OtherKeyHash, HashKeyEql);
        DefineTryConvert(hashClass, "to_hash", static value => value.Reference is RubyHash);
        hashClass.Include(enumerable);
        hashDigMethod = new RubyMethod(false, HashDig);
        hashClass.DefineMethod("dig", hashDigMethod);
        hashClass.DefineMethod("initialize", new RubyMethod(true, InitializeHash));
        enumeratorClass = new RubyClass("Enumerator", classClass, objectClass);
        enumeratorClass.Include(enumerable);
        enumeratorClass.SupportsOrdinaryAllocation = false;
        enumeratorClass.DefineMethod("each", new RubyMethod(false, MethodEnumeratorEach));
        enumeratorClass.DefineMethod("size", new RubyMethod(false, (receiver, arguments) =>
        {
            if (!arguments.IsEmpty)
                throw ArgumentError(arguments.Length, "0");
            var enumerator = (RubyMethodEnumerator)receiver.Reference!;
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.ArrayCombination)
                return ArrayCombinationSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.ArrayRepeatedCombination)
                return ArrayRepeatedCombinationSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.ArrayPermutation)
                return ArrayPermutationSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.ArrayRepeatedPermutation)
                return ArrayRepeatedPermutationSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.ArrayCycle)
                return ArrayCycleSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.EnumerableSizeWithArguments)
                return EnumerableSize(enumerator.Receiver);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.EnumerableEachSlice)
                return EnumerableEachSliceSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.EnumerableEachCons)
                return EnumerableEachConsSize(enumerator);
            if (enumerator.SizePolicy == RubyMethodEnumeratorSize.EnumerableCycle)
                return EnumerableCycleSize(enumerator);
            if (enumerator.Arguments.Length != 0)
                return nil;
            return enumerator.SizePolicy switch
            {
                RubyMethodEnumeratorSize.EnumerableSize => EnumerableSize(enumerator.Receiver),
                RubyMethodEnumeratorSize.RangeSize => RangeSize((RubyRange)enumerator.Receiver.Reference!),
                RubyMethodEnumeratorSize.LiveCollection => RubyValue.FromInteger(enumerator.Receiver.Reference switch
                {
                    RubyHash hash => hash.Count,
                    RubyArray array => array.Count,
                    _ => throw new InvalidOperationException("Unsupported method Enumerator receiver.")
                }, integerClass),
                RubyMethodEnumeratorSize.LiveStringBytes => RubyValue.FromInteger(
                    ((RubyString)enumerator.Receiver.Reference!).ByteSize, integerClass),
                RubyMethodEnumeratorSize.LiveStringCharacters => RubyValue.FromInteger(
                    ((RubyString)enumerator.Receiver.Reference!).Length, integerClass),
                _ => nil
            };
        }));
        hashClass.DefineMethod("each", new RubyMethod(false,
            (receiver, arguments, block) => HashEach(receiver, arguments, block, "each")));
        hashClass.DefineMethod("each_pair", new RubyMethod(false,
            (receiver, arguments, block) => HashEach(receiver, arguments, block, "each_pair")));
        hashClass.DefineMethod("each_key", new RubyMethod(false,
            (receiver, arguments, block) => HashEach(receiver, arguments, block, "each_key", 0)));
        hashClass.DefineMethod("each_value", new RubyMethod(false,
            (receiver, arguments, block) => HashEach(receiver, arguments, block, "each_value", 1)));
        hashClass.DefineMethod("any?", new RubyMethod(false, HashAny));
        hashClass.DefineMethod("compare_by_identity", new RubyMethod(false, HashCompareByIdentity));
        hashClass.DefineMethod("rehash", new RubyMethod(false, HashRehash));
        hashClass.DefineMethod("compare_by_identity?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyHash)receiver.Reference!).ComparesByIdentity) : throw ArgumentError(arguments.Length, "0")));
        var hashLength = new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(((RubyHash)receiver.Reference!).Count, integerClass) : throw ArgumentError(arguments.Length, "0"));
        hashClass.DefineMethod("length", hashLength);
        hashClass.DefineMethod("size", hashLength);
        hashClass.DefineMethod("empty?", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(((RubyHash)receiver.Reference!).Count == 0) : throw ArgumentError(arguments.Length, "0")));
        hashClass.DefineMethod("keys", new RubyMethod(false, (receiver, arguments) => HashEntryArray(receiver, arguments, 0)));
        hashClass.DefineMethod("values", new RubyMethod(false, (receiver, arguments) => HashEntryArray(receiver, arguments, 1)));
        hashClass.DefineMethod("to_a", new RubyMethod(false, (receiver, arguments) => HashEntryArray(receiver, arguments, 2)));
        var hashKey = new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(((RubyHash)receiver.Reference!).TryGet(arguments[0], out _)) : throw ArgumentError(arguments.Length, "1"));
        hashClass.DefineMethod("key?", hashKey);
        hashClass.DefineMethod("has_key?", hashKey);
        hashClass.DefineMethod("include?", hashKey);
        hashClass.DefineMethod("member?", hashKey);
        var hashValue = new RubyMethod(false, HashHasValue);
        hashClass.DefineMethod("value?", hashValue);
        hashClass.DefineMethod("has_value?", hashValue);
        hashClass.DefineMethod("key", new RubyMethod(false, HashKey));
        hashClass.DefineMethod("compact", new RubyMethod(false, HashCompact));
        hashClass.DefineMethod("compact!", new RubyMethod(false, HashCompactBang));
        hashClass.DefineMethod("delete_if", new RubyMethod(false, HashDeleteIf));
        hashClass.DefineMethod("keep_if", new RubyMethod(false, HashKeepIf));
        hashClass.DefineMethod("reject", new RubyMethod(false, HashReject));
        hashClass.DefineMethod("transform_values", new RubyMethod(false, HashTransformValues));
        hashClass.DefineMethod("transform_values!", new RubyMethod(false, HashTransformValuesBang));
        hashClass.DefineMethod("transform_keys", new RubyMethod(false, HashTransformKeys));
        hashClass.DefineMethod("transform_keys!", new RubyMethod(false, HashTransformKeysBang));
        hashClass.DefineMethod("slice", new RubyMethod(false, (receiver, arguments, _) => HashSlice(receiver, arguments)));
        hashClass.DefineMethod("except", new RubyMethod(false, (receiver, arguments, _) => HashExcept(receiver, arguments)));
        hashClass.DefineMethod("reject!", new RubyMethod(false, HashRejectBang));
        hashClass.DefineMethod("select", new RubyMethod(false, (receiver, arguments, block) => HashSelect(receiver, arguments, block, "select")));
        hashClass.DefineMethod("filter", new RubyMethod(false, (receiver, arguments, block) => HashSelect(receiver, arguments, block, "filter")));
        hashClass.DefineMethod("select!", new RubyMethod(false, (receiver, arguments, block) => HashSelectBang(receiver, arguments, block, "select!")));
        hashClass.DefineMethod("filter!", new RubyMethod(false, (receiver, arguments, block) => HashSelectBang(receiver, arguments, block, "filter!")));
        hashClass.DefineMethod("invert", new RubyMethod(false, (receiver, arguments, _) => HashInvert(receiver, arguments)));
        hashClass.DefineMethod("to_h", new RubyMethod(false, HashToH));
        hashClass.DefineMethod("fetch", new RubyMethod(false, HashFetch));
        hashClass.DefineMethod("fetch_values", new RubyMethod(false, HashFetchValues));
        hashClass.DefineMethod("==", new RubyMethod(false, (receiver, args) => HashEquals(receiver, args, eql: false)));
        hashClass.DefineMethod("eql?", new RubyMethod(false, (receiver, args) => HashEquals(receiver, args, eql: true)) { Arity = 1 });
        hashClass.DefineMethod("<=", new RubyMethod(false, (receiver, arguments, _) => HashRelation(receiver, arguments, false, false)));
        hashClass.DefineMethod("<", new RubyMethod(false, (receiver, arguments, _) => HashRelation(receiver, arguments, false, true)));
        hashClass.DefineMethod(">=", new RubyMethod(false, (receiver, arguments, _) => HashRelation(receiver, arguments, true, false)));
        hashClass.DefineMethod(">", new RubyMethod(false, (receiver, arguments, _) => HashRelation(receiver, arguments, true, true)));
        hashClass.DefineMethod("shift", new RubyMethod(false, (receiver, arguments, block) =>
        {
            if (!arguments.IsEmpty)
                throw ZeroArgumentError(arguments.Length, block);
            var hash = (RubyHash)receiver.Reference!;
            CheckHashMutable(hash, block);
            return hash.TryShift(out var key, out var value)
                ? new RubyArray(arrayClass, [key, value]) : nil;
        }));
        hashClass.DefineMethod("clear", new RubyMethod(false, (receiver, arguments, block) =>
        {
            if (!arguments.IsEmpty)
                throw ZeroArgumentError(arguments.Length, block);
            var hash = (RubyHash)receiver.Reference!;
            CheckHashMutable(hash, block);
            hash.Clear();
            return receiver;
        }));
        hashClass.DefineMethod("replace", new RubyMethod(false, HashReplace));
        hashClass.DefineMethod("merge", new RubyMethod(false,
            (receiver, arguments, block) => HashMerge(receiver, arguments, block, true)));
        var hashMergeBang = new RubyMethod(false,
            (receiver, arguments, block) => HashMerge(receiver, arguments, block, false));
        hashClass.DefineMethod("merge!", hashMergeBang);
        hashClass.DefineMethod("update", hashMergeBang);
        hashClass.DefineMethod("delete", new RubyMethod(false, (receiver, arguments, block, owner, source, policy) =>
        {
            arguments = RubyMethod.StripKeywords(arguments);
            if (arguments.Length != 1)
                throw FixedArgumentError(arguments.Length, 1, block);
            var hash = (RubyHash)receiver.Reference!;
            CheckHashMutable(hash, block);
            var key = arguments[0];
            if (hash.TryDelete(key, out var value))
                return value;
            return block is not null ? block([key]) : nil;
        }));
        hashClass.DefineMethod("deconstruct_keys", new RubyMethod(false, (receiver, args) =>
            args.Length == 1 ? receiver : throw ArgumentError(args.Length, "1")));
        hashClass.DefineMethod("[]", new RubyMethod(false, (receiver, args) =>
        {
            if (args.Length != 1)
                throw ArgumentError(args.Length, "1");
            return HashAref(receiver, args[0]);
        }));
        hashClass.DefineMethod("default", new RubyMethod(false, (receiver, args) =>
            args.Length <= 1 ? HashDefault(receiver, args) : throw ArgumentError(args.Length, "0..1")));
        hashClass.DefineMethod("default=", new RubyMethod(false, (receiver, args, block) =>
        {
            if (args.Length != 1)
                throw FixedArgumentError(args.Length, 1, block);
            var hash = (RubyHash)receiver.Reference!;
            CheckHashMutable(hash, block);
            hash.SetScalarDefault(args[0]);
            return args[0];
        }));
        procClass.DefineMethod("to_proc", new RubyMethod(false, (receiver, args) =>
            args.IsEmpty ? receiver : throw ArgumentError(args.Length, "0")));
        hashClass.DefineMethod("default_proc", new RubyMethod(false, (receiver, args) =>
            args.IsEmpty ? HashDefaultProc(receiver) : throw ArgumentError(args.Length, "0")));
        hashClass.DefineMethod("default_proc=", new RubyMethod(false, SetHashDefaultProc));
        hashClass.DefineMethod("values_at", new RubyMethod(false, (receiver, args) => HashValuesAt(receiver, args)));
        hashClass.DefineMethod("assoc", new RubyMethod(false, (receiver, args) => HashAssociation(receiver, args, false)));
        hashClass.DefineMethod("rassoc", new RubyMethod(false, (receiver, args) => HashAssociation(receiver, args, true)));
        hashClass.DefineMethod("[]=", new RubyMethod(false, (receiver, args, block) =>
        {
            if (args.Length != 2)
                throw FixedArgumentError(args.Length, 2, block);
            var hash = (RubyHash)receiver.Reference!;
            SetHashEntry(hash, args[0], args[1], block);
            return args[1];
        }));
        classType.InitializeMethods(nil, NewInstance);
        moduleType.InitializeMethods(stringClass, arrayClass, (target, module, prepend) =>
        {
            target.AddMixin(module, prepend);
            if (target == integerClass && prepend)
                redefinedIntegerOperators = ulong.MaxValue;
        }, MarkIntegerOperatorRedefined, ModuleFunction, ProtectMethods,
            (receiver, name) => CreateUndefinedMethodError(receiver, name, -1), ArgumentError);
        classClass.UndefineMethod("module_function");
        symbolClass = new RubyClass("Symbol", classClass, objectClass);
        symbolClass.Include(comparable);
        symbolClass.DefineMethod("to_s", new RubyMethod(false, (receiver, arguments) =>
        {
            var symbol = (RubySymbol)receiver.Reference!;
            if (symbol.EncodedName is { } encoded)
            {
                if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
                return new RubyString(stringClass, encoded.Encoding, encoded.Bytes.ToArray());
            }
            var name = symbol.Name;
            return System.Text.Ascii.IsValid(name)
                ? stringClass.CreateAsciiString(arguments, name)
                : stringClass.CreateString(arguments, name);
        }));
        symbolClass.DefineMethod("inspect", new RubyMethod(false, (receiver, arguments) =>
        {
            if (!arguments.IsEmpty)
                throw ArgumentError(arguments.Length, "0");
            var symbol = (RubySymbol)receiver.Reference!;
            if (symbol.EncodedName is { } encoded)
                return stringClass.CreateString([], ":" + RubyStringFormatter.Quote(encoded));
            var display = DescribeSymbol(symbol.Name);
            // CRuby uses US-ASCII for bare ASCII names, UTF-8 for quoted names
            // even when their escaped representation contains only ASCII bytes.
            return display[1] != '"' && System.Text.Ascii.IsValid(display)
                ? stringClass.CreateAsciiString([], display)
                : stringClass.CreateString([], display);
        }));
        // Retain the native Warning object independently of constant rebinding.
        warningModule = new RubyModule("Warning", moduleClass);
        GetSingletonClass(warningModule, offset: -1).Include(warningModule);
        objectClass.SetConstant("Warning", warningModule);
        var kernel = new RubyKernelModule(moduleClass, nil, output, ConvertToString, ObjectToString,
            RequireFeature, ArgumentError);
        kernel.DefineMethod("send", new RubyMethod(false, ReflectiveSend) { Arity = -1, UsesCallerFrame = true });
        kernel.DefineMethod("public_send", new RubyMethod(false, PublicSend) { Arity = -1 });
        kernel.DefineMethod("instance_variable_get", new RubyMethod(false, InstanceVariableGet) { Arity = 1 });
        kernel.DefineMethod("instance_variable_defined?", new RubyMethod(false, InstanceVariableDefined) { Arity = 1 });
        kernel.DefineMethod("instance_variable_set", new RubyMethod(false, InstanceVariableSet) { Arity = 2 });
        kernel.DefineMethod("remove_instance_variable", new RubyMethod(false, RemoveInstanceVariable) { Arity = 1 });
        kernel.DefineMethod("instance_variables", new RubyMethod(false, InstanceVariables) { Arity = 0 });
        objectClass.Superclass!.DefineMethod("__send__", new RubyMethod(false, ReflectiveSend) { Arity = -1, UsesCallerFrame = true });
        kernel.DefineMethod("inspect", new RubyMethod(false, ObjectInspect) { Arity = 0 });
        basicObjectHash = new RubyMethod(false, ObjectHash) { Arity = 0 };
        kernel.DefineMethod("hash", basicObjectHash);
        var arrayInspect = new RubyMethod(false, ArrayInspect) { Arity = 0 };
        arrayClass.DefineMethod("inspect", arrayInspect);
        arrayClass.DefineMethod("to_s", arrayInspect);
        var hashInspect = new RubyMethod(false, HashInspect) { Arity = 0 };
        hashClass.DefineMethod("inspect", hashInspect);
        hashClass.DefineMethod("to_s", hashInspect);
        nativeComparisonKernel = kernel;
        defaultRespondTo = new RubyMethod(false, ObjectRespondTo) { Arity = -2 };
        defaultRespondToMissing = new RubyMethod(true, (_, args) => args.Length == 2
            ? rubyFalse : throw ArgumentError(args.Length, "2")) { Arity = 2 };
        kernel.DefineMethod("respond_to?", defaultRespondTo);
        kernel.DefineMethod("respond_to_missing?", defaultRespondToMissing);
        objectClass.Include(kernel);
        kernel.DefineMethod("nil?", new RubyMethod(false, (_, arguments) =>
            arguments.IsEmpty ? rubyFalse : throw ArgumentError(arguments.Length, "0")));
        nilClass.DefineMethod("nil?", new RubyMethod(false, (_, arguments) =>
            arguments.IsEmpty ? rubyTrue : throw ArgumentError(arguments.Length, "0")));
        nilClass.DefineMethod("to_i", new RubyMethod(false, (_, _) => RubyValue.FromInteger(0, integerClass))
            { Arity = 0, FixedArityError = FixedArgumentError });
        nilClass.DefineMethod("to_f", new RubyMethod(false, (_, _) => new RubyFloat(floatClass, 0.0))
            { Arity = 0, FixedArityError = FixedArgumentError });
        nilClass.DefineMethod("to_a", new RubyMethod(false, (_, arguments, block) =>
            arguments.IsEmpty ? new RubyArray(arrayClass, []) : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        nilClass.DefineMethod("to_h", new RubyMethod(false, (_, arguments, block) =>
            arguments.IsEmpty ? new RubyHash(hashClass, hashKeyMethods) : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        kernel.DefineMethod("eql?", new RubyMethod(false, (receiver, args) =>
            args.Length == 1 ? Boolean(NativeValueIdentity(receiver, args[0])) : throw ArgumentError(args.Length, "1")) { Arity = 1 });
        kernel.DefineMethod("instance_of?", new RubyMethod(false, ObjectInstanceOf));
        kernel.DefineMethod("kind_of?", new RubyMethod(false, ObjectKindOf));
        kernel.DefineMethod("is_a?", new RubyMethod(false, ObjectKindOf));
        kernel.DefineMethod("<=>", new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? NativeEqual(receiver, arguments[0])
                ? RubyValue.FromInteger(0, integerClass) : nil : throw ArgumentError(arguments.Length, "1")));
        var kernelSingleton = GetSingletonClass(kernel, offset: -1);
        var eval = new RubyMethod(true, KernelEval) { Arity = -2 };
        kernel.DefineMethod("eval", eval);
        kernelSingleton.DefineMethod("eval", eval.WithVisibility(RubyMethodVisibility.Public));
        InitializeBinding(kernel, kernelSingleton);
        InitializeRational(kernel, kernelSingleton);
        InitializeComplex(kernel, kernelSingleton);
        var load = new RubyMethod(true, KernelLoad) { Arity = -1 };
        kernel.DefineMethod("load", load);
        kernelSingleton.DefineMethod("load", load.WithVisibility(RubyMethodVisibility.Public));
        kernelSingleton.DefineMethod("require", new RubyMethod(false, (receiver, arguments, block, owner, sourceContext, _) =>
            arguments.Length == 1 ? RequireFeature(arguments[0], sourceContext, relative: false, block) : throw ArgumentError(arguments.Length, "1")));
        kernelSingleton.DefineMethod("require_relative", new RubyMethod(false, (receiver, arguments, block, owner, sourceContext, _) =>
            arguments.Length == 1 ? RequireFeature(arguments[0], sourceContext, relative: true, block) : throw ArgumentError(arguments.Length, "1")));
        main = new RubyObject(objectClass);
        var mainClass = GetSingletonClass(main, offset: -1);
        var mainDisplay = new RubyMethod(false, (_, args) =>
            args.IsEmpty ? new RubyString(stringClass, binaryEncoding, "main") : throw ArgumentError(args.Length, "0"))
            { Arity = 0 };
        mainClass.DefineMethod("to_s", mainDisplay);
        mainClass.DefineMethod("inspect", mainDisplay);

        objectClass.Superclass!.DefineMethod("!", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? Boolean(!IsTruthy(receiver)) : throw ArgumentError(arguments.Length, "0")));
        objectClass.Superclass!.DefineMethod("==", new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(receiver.HasSameIdentity(arguments[0])) : throw ArgumentError(arguments.Length, "1")));
        objectClass.Superclass!.DefineMethod("equal?", new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(NativeValueIdentity(receiver, arguments[0])) : throw ArgumentError(arguments.Length, "1")));
        objectClass.Superclass!.DefineMethod("!=", new RubyMethod(false, (receiver, arguments) =>
        {
            if (arguments.Length != 1)
                throw ArgumentError(arguments.Length, "1");
            var context = new RubyCallContext(receiver, -1, AllowsPrivate: true);
            return Boolean(!IsTruthy(receiver.SendMessage(this, "==", arguments, in context)));
        }));
        var defaultCaseEquality = new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(NativeEqual(receiver, arguments[0]))
                : throw ArgumentError(arguments.Length, "1"));
        kernel.DefineMethod("===", defaultCaseEquality);
        nilClass.DefineMethod("===", defaultCaseEquality);
        rubyTrue.Class.DefineMethod("===", defaultCaseEquality);
        rubyFalse.Class.DefineMethod("===", defaultCaseEquality);
        moduleClass.DefineMethod("===", new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(IsAncestor(GetLookupClass(arguments[0]), (RubyModule)receiver.Reference!))
                : throw ArgumentError(arguments.Length, "1")));
        moduleClass.DefineMethod("include?", new RubyMethod(false, ModuleIncludes) { Arity = 1 });
        moduleClass.DefineMethod("included_modules", new RubyMethod(false, ModuleIncludedModules) { Arity = 0 });
        integerClass.DefineMethod("==", new RubyMethod(false, (receiver, arguments) =>
            NumericEquals(receiver, arguments, caseEquality: false)));
        numericClass.DefineMethod("<=>", new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? NativeValueIdentity(receiver, arguments[0])
                ? RubyValue.FromInteger(0, integerClass) : nil : throw ArgumentError(arguments.Length, "1")));
        nativeIntegerComparison = new RubyMethod(false, NumericCompare);
        nativeFloatComparison = new RubyMethod(false, NumericCompare);
        integerClass.DefineMethod("<=>", nativeIntegerComparison);
        floatClass.DefineMethod("<=>", nativeFloatComparison);
        symbolClass.DefineMethod("<=>", new RubyMethod(false, SymbolCompare));
        moduleClass.DefineMethod("<=>", new RubyMethod(false, ModuleCompare));
        moduleClass.DefineMethod(">", new RubyMethod(false, (receiver, arguments) => ModuleRelation(receiver, arguments, greater: true)));
        moduleClass.DefineMethod("<", new RubyMethod(false, (receiver, arguments) => ModuleRelation(receiver, arguments, greater: false)));
        integerClass.DefineMethod("coerce", new RubyMethod(false, IntegerCoerce));
        floatClass.DefineMethod("eql?", new RubyMethod(false, (receiver, args) =>
            args.Length == 1 ? Boolean(args[0].Reference is RubyFloat right && ((RubyFloat)receiver.Reference!).Value == right.Value)
                : throw ArgumentError(args.Length, "1")) { Arity = 1 });
        floatClass.DefineMethod("hash", new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? RubyValue.FromInteger(((RubyFloat)receiver.Reference!).ValueHash(), integerClass)
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        floatClass.DefineMethod("coerce", new RubyMethod(false, FloatCoerce));
        floatClass.DefineMethod("zero?", new RubyMethod(false, (receiver, _) =>
            Boolean(((RubyFloat)receiver.Reference!).Value == 0.0))
            { Arity = 0, FixedArityError = FixedArgumentError });
        floatClass.DefineMethod("positive?", new RubyMethod(false, (receiver, _) =>
            Boolean(((RubyFloat)receiver.Reference!).Value > 0.0))
            { Arity = 0, FixedArityError = FixedArgumentError });
        floatClass.DefineMethod("negative?", new RubyMethod(false, (receiver, _) =>
            Boolean(((RubyFloat)receiver.Reference!).Value < 0.0))
            { Arity = 0, FixedArityError = FixedArgumentError });
        floatClass.DefineMethod("nan?", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? Boolean(double.IsNaN(((RubyFloat)receiver.Reference!).Value))
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        floatClass.DefineMethod("infinite?", new RubyMethod(false, (receiver, arguments) =>
            !arguments.IsEmpty ? throw ArgumentError(arguments.Length, "0") :
            double.IsInfinity(((RubyFloat)receiver.Reference!).Value)
                ? RubyValue.FromInteger(Math.Sign(((RubyFloat)receiver.Reference!).Value), integerClass) : nil));
        floatClass.DefineMethod("finite?", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? Boolean(double.IsFinite(((RubyFloat)receiver.Reference!).Value))
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        floatClass.DefineMethod("next_float", FloatStepMethod(Math.BitIncrement));
        floatClass.DefineMethod("prev_float", FloatStepMethod(Math.BitDecrement));
        numericClass.DefineMethod("-@", new RubyMethod(false, NumericUnaryMinus) { Arity = 0 });
        numericClass.DefineMethod("div", new RubyMethod(false, (receiver, arguments, block) =>
            NumericDiv(receiver, BinaryNumericOperand(arguments, block), divisionPairs, block)) { Arity = 1 });
        numericClass.DefineMethod("quo", new RubyMethod(false, NumericQuo) { Arity = 1 });
        numericClass.DefineMethod("fdiv", new RubyMethod(false, NumericFdiv) { Arity = 1 });
        numericClass.DefineMethod("%", InheritedModuloMethod());
        numericClass.DefineMethod("modulo", InheritedModuloMethod());
        numericClass.DefineMethod("divmod", new RubyMethod(false, InheritedDivMod) { Arity = 1 });
        foreach (var name in new[] { "numerator", "denominator" })
        {
            numericClass.DefineMethod(name, new RubyMethod(false, (receiver, arguments, block) =>
            {
                if (!arguments.IsEmpty)
                    throw ZeroArgumentError(arguments.Length, block);
                if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                    throw SystemStackError();

                // CRuby calls both methods dynamically. Even a non-Rational can supply the reader.
                var fraction = InvokeRangeMethod(receiver, "to_r", [], null, null, null, null, initializeArityError: true);
                return InvokeRangeMethod(fraction, name, [], null, null, null, null, initializeArityError: true);
            }) { Arity = 0 });
        }
        numericClass.DefineMethod("remainder", new RubyMethod(false, (receiver, arguments, block) =>
            NumericRemainder(receiver, BinaryNumericOperand(arguments, block), block)) { Arity = 1 });
        numericClass.DefineMethod("abs2", new RubyMethod(false, (receiver, arguments, block) =>
        {
            if (!arguments.IsEmpty)
                throw ZeroArgumentError(arguments.Length, block);
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw SystemStackError();
            return InvokeRangeMethod(receiver, "*", [receiver], null, null, null, null, initializeArityError: true);
        }) { Arity = 0 });
        foreach (var name in new[] { "abs", "magnitude" })
        {
            numericClass.DefineMethod(name, new RubyMethod(false, (receiver, arguments, block) =>
                NumericAbsoluteValue(receiver, arguments, block, name)) { Arity = 0 });
            floatClass.DefineMethod(name, new RubyMethod(false, (receiver, _) => FloatAbsoluteValue(receiver))
                { Arity = 0, FixedArityError = FixedArgumentError });
        }
        foreach (var numeric in new[] { integerClass, floatClass })
        {
            numeric.DefineMethod("-", new RubyMethod(false, NumericSubtract) { Arity = 1 });
            numeric.DefineMethod("%", NumericDivModMethod(withQuotient: false));
            numeric.DefineMethod("modulo", NumericDivModMethod(withQuotient: false));
            numeric.DefineMethod("divmod", NumericDivModMethod(withQuotient: true));
            numeric.DefineMethod(">", new RubyMethod(false, (receiver, arguments) =>
                NumericRelation(receiver, arguments, greater: true)));
            numeric.DefineMethod("<", new RubyMethod(false, (receiver, arguments) =>
                NumericRelation(receiver, arguments, greater: false)));
        }
        nativeIntegerLess = integerClass.FindOwnMethod("<")!;
        nativeIntegerGreater = integerClass.FindOwnMethod(">")!;
        integerClass.DefineMethod("===", new RubyMethod(false, (receiver, arguments) =>
            NumericEquals(receiver, arguments, caseEquality: true)));
        floatClass.DefineMethod("==", new RubyMethod(false, (receiver, arguments) =>
            NumericEquals(receiver, arguments, caseEquality: false)));
        floatClass.DefineMethod("===", new RubyMethod(false, (receiver, arguments) =>
            NumericEquals(receiver, arguments, caseEquality: true)));
        var symbolEquality = new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(NativeValueIdentity(receiver, arguments[0]))
                : throw ArgumentError(arguments.Length, "1")) { Arity = 1 };
        symbolClass.DefineMethod("==", symbolEquality);
        symbolClass.DefineMethod("===", symbolEquality);
        var stringEquality = new RubyMethod(false, (receiver, arguments) =>
            arguments.Length == 1 ? Boolean(arguments[0].Reference is RubyString other &&
                RubyString.EqualsBytesAndEncoding((RubyString)receiver.Reference!, other)) : throw ArgumentError(arguments.Length, "1"));
        stringClass.DefineMethod("==", new RubyMethod(false, StringEquals));
        stringClass.DefineMethod("===", new RubyMethod(false, StringEquals));
        stringClass.DefineMethod("eql?", stringEquality);
        foreach (var type in new[] { integerClass, floatClass, (RubyClass)stringClass, symbolClass })
            basicEqlOperators[type] = type.FindOwnMethod("==")!;

        exceptionClass = new RubyClass("Exception", classClass, objectClass);
        InitializeObjectFreeze(kernel);
        standardErrorClass = new RubyClass("StandardError", classClass, exceptionClass);
        noMatchingPatternErrorClass = new RubyClass("NoMatchingPatternError", classClass, standardErrorClass);
        noMatchingPatternKeyErrorClass = new RubyClass("NoMatchingPatternKeyError", classClass, noMatchingPatternErrorClass);
        foreach (var name in new[] { "key", "matchee" })
            noMatchingPatternKeyErrorClass.DefineMethod(name, new RubyMethod(false, (receiver, args) =>
                args.IsEmpty ? ReadInstanceVariable(receiver, name) : throw ArgumentError(args.Length, "0")));
        runtimeErrorClass = new RubyClass("RuntimeError", classClass, standardErrorClass);
        argumentErrorClass = new RubyClass("ArgumentError", classClass, standardErrorClass);
        localJumpErrorClass = new RubyClass("LocalJumpError", classClass, standardErrorClass);
        systemStackErrorClass = new RubyClass("SystemStackError", classClass, exceptionClass);
        uncaughtThrowErrorClass = new RubyClass("UncaughtThrowError", classClass, argumentErrorClass);
        exceptionClass.DefineMethod("message", new RubyMethod(false, ExceptionMessage));
        exceptionClass.DefineMethod("to_s", new RubyMethod(false, ExceptionMessage));
        exceptionClass.DefineMethod("initialize", new RubyMethod(true, InitializeException));
        uncaughtThrowErrorClass.DefineMethod("tag", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? ReadInstanceVariable(receiver, "tag") : throw ArgumentError(arguments.Length, "0")));
        uncaughtThrowErrorClass.DefineMethod("value", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? ReadInstanceVariable(receiver, "value") : throw ArgumentError(arguments.Length, "0")));
        kernel.DefineMethod("raise", new RubyMethod(true, RaiseError));
        kernel.DefineMethod("fail", new RubyMethod(true, RaiseError));
        kernel.DefineMethod("catch", new RubyMethod(true, CatchThrow));
        kernel.DefineMethod("throw", new RubyMethod(true, ThrowTag));
        kernel.DefineMethod("class", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? receiver.Reference?.Class ?? integerClass : throw ArgumentError(arguments.Length, "0")));

        RubyValue ExceptionMessage(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
        {
            if (!arguments.IsEmpty)
                throw ArgumentError(arguments.Length, "0");
            var error = (RubyException)receiver.Reference!;
            return error.DeferredMessage?.Invoke() ?? error.RetainedMessage ?? new RubyString(stringClass, error.Message);
        }

        frozenErrorClass = new RubyClass("FrozenError", classClass, runtimeErrorClass);
        frozenErrorClass.DefineMethod("initialize", new RubyMethod(true, InitializeFrozenError) { Arity = -1 });
        frozenErrorClass.DefineMethod("receiver", new RubyMethod(false, FrozenErrorReceiver) { Arity = 0 });
        typeErrorClass = new RubyClass("TypeError", classClass, standardErrorClass);
        encodingErrorClass = new RubyClass("EncodingError", classClass, standardErrorClass);
        encodingCompatibilityErrorClass = new RubyClass("Encoding::CompatibilityError", classClass, encodingErrorClass);
        zeroDivisionErrorClass = new RubyClass("ZeroDivisionError", classClass, standardErrorClass);
        rangeErrorClass = new RubyClass("RangeError", classClass, standardErrorClass);
        indexErrorClass = new RubyClass("IndexError", classClass, standardErrorClass);
        keyErrorClass = new RubyClass("KeyError", classClass, indexErrorClass);
        keyErrorClass.DefineMethod("initialize", new RubyMethod(true, InitializeKeyError));
        foreach (var name in new[] { "key", "receiver" })
            keyErrorClass.DefineMethod(name, new RubyMethod(false, (receiver, arguments) =>
                KeyErrorAttribute(receiver, arguments, name)));
        floatDomainErrorClass = new RubyClass("FloatDomainError", classClass, rangeErrorClass);
        mathModule = new RubyModule("Math", moduleClass);
        mathDomainErrorClass = new RubyClass("Math::DomainError", classClass, standardErrorClass);
        mathModule.SetConstant("DomainError", mathDomainErrorClass);
        mathModule.SetConstant("PI", new RubyFloat(floatClass, Math.PI));
        mathModule.SetConstant("E", new RubyFloat(floatClass, Math.E));
        staticIdentifiers.UnionWith(mathModule.OwnConstantNames);
        integerType.InitializeArithmeticMethods(floatType, rubyTrue, rubyFalse, ArgumentError,
            () => new RubyRaisedException(new RubyException(zeroDivisionErrorClass, "divided by 0"), -1), CoerceDivision,
            (receiver, operand) => CoerceNumeric(receiver, operand, "&", bitwise: true));
        floatType.InitializeArithmeticMethods(stringClass, ArgumentError);
        // Public numeric addition handles mixed numbers/coercion. The existing
        // integer-only static helper and guarded VM opcode keep their contracts.
        nativeIntegerPlus = new RubyMethod(false, IntegerPlus);
        integerClass.DefineMethod("+", nativeIntegerPlus);
        integerClass.DefineMethod("*", new RubyMethod(false, IntegerMultiply) { Arity = 1 });
        integerClass.DefineMethod("**", new RubyMethod(false, IntegerPower) { Arity = 1 });
        integerClass.DefineMethod("pow", new RubyMethod(false, IntegerPow) { Arity = -1 });
        integerClass.DefineMethod("div", new RubyMethod(false, IntegerDiv) { Arity = 1 });
        integerClass.DefineMethod("fdiv", new RubyMethod(false, IntegerFdiv) { Arity = 1 });
        integerClass.DefineMethod("remainder", new RubyMethod(false, IntegerRemainder) { Arity = 1 });
        integerClass.DefineMethod("ceildiv", new RubyMethod(false, IntegerCeilDiv)
            { Arity = 1, FixedArityError = FixedArgumentError });
        integerClass.DefineMethod("|", new RubyMethod(false, IntegerBitOr) { Arity = 1 });
        integerClass.DefineMethod("^", new RubyMethod(false, IntegerBitXor) { Arity = 1 });
        integerClass.DefineMethod("<<", new RubyMethod(false, IntegerLeftShift) { Arity = 1 });
        integerClass.DefineMethod(">>", new RubyMethod(false, IntegerRightShift) { Arity = 1 });
        integerClass.DefineMethod("[]", new RubyMethod(false, IntegerBitReference) { Arity = -1 });
        integerClass.DefineMethod("allbits?", new RubyMethod(false, IntegerAllBits) { Arity = 1 });
        integerClass.DefineMethod("anybits?", new RubyMethod(false, IntegerAnyBits) { Arity = 1 });
        integerClass.DefineMethod("nobits?", new RubyMethod(false, IntegerNoBits) { Arity = 1 });
        integerClass.DefineMethod("gcd", new RubyMethod(false, IntegerGcd) { Arity = 1 });
        integerClass.DefineMethod("lcm", new RubyMethod(false, IntegerLcm) { Arity = 1 });
        integerClass.DefineMethod("gcdlcm", new RubyMethod(false, IntegerGcdLcm) { Arity = 1 });
        integerClass.DefineMethod("succ", new RubyMethod(false, IntegerSuccessor) { Arity = 0 });
        integerClass.DefineMethod("next", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? NextInteger(receiver) : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        integerType.InitializePrimitiveMethods(FixedArgumentError);
        staticIdentifiers.Add("sqrt");
        GetSingletonClass(integerClass, offset: -1).DefineMethod("sqrt", new RubyMethod(false, IntegerSquareRoot) { Arity = 1 });
        DefineTryConvert(integerClass, "to_int", static value => value.IsInteger);
        integerClass.DefineMethod("digits", new RubyMethod(false, IntegerDigits) { Arity = -1 });
        integerClass.DefineMethod("floor", new RubyMethod(false, (receiver, arguments, block) =>
            RoundIntegerDecimal(receiver, RoundingPrecision(arguments, block), block, ceiling: false)) { Arity = -1 });
        integerClass.DefineMethod("ceil", new RubyMethod(false, (receiver, arguments, block) =>
            RoundIntegerDecimal(receiver, RoundingPrecision(arguments, block), block, ceiling: true)) { Arity = -1 });
        integerClass.DefineMethod("truncate", new RubyMethod(false, IntegerTruncate) { Arity = -1 });
        numericClass.DefineMethod("to_int", new RubyMethod(false, NumericToInteger) { Arity = 0 });
        integerClass.DefineMethod("to_f", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? new RubyFloat(floatClass, IntegerToDouble(receiver))
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        floatClass.DefineMethod("to_f", new RubyMethod(false, (receiver, _) => receiver)
            { Arity = 0, FixedArityError = FixedArgumentError });
        var floatToInteger = new RubyMethod(false, FloatToInteger) { Arity = 0 };
        floatClass.DefineMethod("to_i", floatToInteger);
        floatClass.DefineMethod("to_int", floatToInteger);
        floatClass.DefineMethod("floor", new RubyMethod(false, FloatFloor) { Arity = -1 });
        floatClass.DefineMethod("+", new RubyMethod(false, FloatPlus));
        RememberComplexComponentOperators();
        floatClass.DefineMethod("*", new RubyMethod(false, FloatMultiply) { Arity = 1 });
        floatClass.DefineMethod("/", new RubyMethod(false, FloatDivide) { Arity = 1 });
        floatClass.DefineMethod("quo", FloatQuotientMethod());
        floatClass.DefineMethod("fdiv", FloatQuotientMethod());
        floatClass.DefineMethod("**", new RubyMethod(false, FloatPower) { Arity = 1 });
        nameErrorClass = new RubyClass("NameError", classClass, standardErrorClass);
        nameErrorClass.DefineMethod("initialize", new RubyMethod(true, InitializeNameError) { Arity = -1 });
        nameErrorClass.DefineMethod("name", new RubyMethod(false, NameErrorName) { Arity = 0 });
        nameErrorClass.DefineMethod("receiver", new RubyMethod(false, NameErrorReceiver) { Arity = 0 });
        noMethodErrorClass = new RubyClass("NoMethodError", classClass, nameErrorClass);
        var scriptErrorClass = new RubyClass("ScriptError", classClass, exceptionClass);
        syntaxErrorClass = new RubyClass("SyntaxError", classClass, scriptErrorClass);
        loadErrorClass = new RubyClass("LoadError", classClass, scriptErrorClass);
        loadErrorClass.DefineMethod("path", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? ReadInstanceVariable(receiver, "path") : throw ArgumentError(arguments.Length, "0")));

        foreach (var specialClass in new[] { classClass, moduleClass, encodingClass, arrayClass, integerClass, floatClass, rationalClass,
            symbolClass, nilClass, rubyTrue.Class, rubyFalse.Class, exceptionClass, standardErrorClass,
            runtimeErrorClass, frozenErrorClass, typeErrorClass, zeroDivisionErrorClass, rangeErrorClass, indexErrorClass, keyErrorClass, floatDomainErrorClass, encodingErrorClass, encodingCompatibilityErrorClass, procClass, nameErrorClass, noMethodErrorClass,
            scriptErrorClass, syntaxErrorClass, loadErrorClass, argumentErrorClass, localJumpErrorClass, systemStackErrorClass, uncaughtThrowErrorClass, noMatchingPatternErrorClass, noMatchingPatternKeyErrorClass, mathDomainErrorClass })
            specialClass.SupportsOrdinaryAllocation = false;

        objectClass.Superclass!.DefineMethod("initialize", new RubyMethod(true, (_, arguments) =>
            arguments.IsEmpty ? nil : throw ArgumentError(arguments.Length, "0")));
        defaultMethodMissing = new RubyMethod(true, (receiver, arguments) =>
        {
            if (arguments.IsEmpty)
                throw ArgumentError(0, "1+");
            if (arguments[0].Reference is not RubySymbol symbol)
                throw ClassTypeError(-1, "method name must be a Symbol");
            if (pendingDispatchMethodMissing is { } dispatch && receiver.HasSameIdentity(dispatch.Receiver) &&
                ReferenceEquals(symbol, dispatch.Name))
                throw CreateDispatchMethodError(receiver, SymbolNameString(symbol),
                    deniedVisibility: dispatch.UsesPublicReason ? publicMissingVisibility : dispatch.DeniedVisibility);
            if (pendingRangeMethodMissing is { } missing && receiver.HasSameIdentity(missing.Receiver) &&
                ReferenceEquals(symbol, missing.Name))
                throw RangeMethodMissingError(receiver, symbol.Name);
            if (pendingReflectiveMethodMissing is { } reflective && receiver.HasSameIdentity(reflective.Receiver) &&
                ReferenceEquals(symbol, reflective.Name))
                throw CreateDispatchMethodError(receiver, SymbolNameString(symbol));
            throw CreateUndefinedMethodError(receiver, symbol.Name, -1);
        });
        objectClass.Superclass!.DefineMethod("method_missing", defaultMethodMissing);

        foreach (var module in new RubyModule[]
        {
            objectClass.Superclass!, objectClass, moduleClass, classClass, kernel, comparable, enumerable, mathModule,
            stringClass, numericClass, integerClass, floatClass, rationalClass, complexClass, arrayClass, nilClass, rubyTrue.Class, rubyFalse.Class, symbolClass,
            exceptionClass, standardErrorClass, typeErrorClass, zeroDivisionErrorClass, rangeErrorClass, indexErrorClass, keyErrorClass, floatDomainErrorClass, encodingErrorClass, nameErrorClass, noMethodErrorClass,
            scriptErrorClass, syntaxErrorClass, loadErrorClass, runtimeErrorClass, frozenErrorClass,
            argumentErrorClass, localJumpErrorClass, systemStackErrorClass, uncaughtThrowErrorClass, noMatchingPatternErrorClass, noMatchingPatternKeyErrorClass, hashClass, rangeClass, procClass, bindingClass, encodingClass, enumeratorClass
        })
        {
            objectClass.SetConstant(module.Name, module);
            staticIdentifiers.Add(module.Name);
            staticIdentifiers.UnionWith(module.OwnMethodNames);
        }
        staticIdentifiers.UnionWith(["size", "to_str"]);
        floatClass.SetConstant("RADIX", RubyValue.FromInteger(2, integerClass));
        floatClass.SetConstant("MANT_DIG", RubyValue.FromInteger(53, integerClass));
        floatClass.SetConstant("DIG", RubyValue.FromInteger(15, integerClass));
        floatClass.SetConstant("MIN_EXP", RubyValue.FromInteger(-1021, integerClass));
        floatClass.SetConstant("MAX_EXP", RubyValue.FromInteger(1024, integerClass));
        floatClass.SetConstant("MIN_10_EXP", RubyValue.FromInteger(-307, integerClass));
        floatClass.SetConstant("MAX_10_EXP", RubyValue.FromInteger(308, integerClass));
        // DBL_MIN is the smallest positive normal value. DBL_EPSILON is the gap above 1.0.
        floatClass.SetConstant("MIN", new RubyFloat(floatClass, Math.ScaleB(1.0, -1022)));
        floatClass.SetConstant("MAX", new RubyFloat(floatClass, double.MaxValue));
        floatClass.SetConstant("EPSILON", new RubyFloat(floatClass, Math.ScaleB(1.0, -52)));
        floatClass.SetConstant("INFINITY", new RubyFloat(floatClass, double.PositiveInfinity));
        // CRuby's nan("") has a clear sign bit on the reference platform.
        floatClass.SetConstant("NAN", new RubyFloat(floatClass, Math.Abs(double.NaN)));
        staticIdentifiers.UnionWith(floatClass.OwnConstantNames);
        encodingClass.SetConstant("UTF_8", utf8Encoding);
        encodingClass.SetConstant("US_ASCII", usAsciiEncoding);
        encodingClass.SetConstant("ASCII_8BIT", binaryEncoding);
        encodingClass.SetConstant("BINARY", binaryEncoding);
        encodingClass.SetConstant("CompatibilityError", encodingCompatibilityErrorClass);
        staticIdentifiers.UnionWith(encodingClass.OwnConstantNames);
        staticIdentifiers.UnionWith(objectClass.OwnConstantNames);
        staticIdentifiers.UnionWith(globals.Keys);
    }

    private RubyMethod FloatStepMethod(Func<double, double> step) => new(false, (receiver, arguments, block) =>
    {
        if (!arguments.IsEmpty) throw ZeroArgumentError(arguments.Length, block);
        var value = ((RubyFloat)receiver.Reference!).Value;
        // CRuby's nextafter quiets signaling NaNs and preserves their sign and payload.
        const ulong quietBit = 1UL << 51;
        var adjacent = double.IsNaN(value)
            ? BitConverter.UInt64BitsToDouble(BitConverter.DoubleToUInt64Bits(value) | quietBit)
            : step(value);
        return new RubyFloat(floatClass, adjacent);
    }) { Arity = 0 };

    private RubyValue Boolean(bool value) => value ? rubyTrue : rubyFalse;

    private static bool IsReadOnlyLoaderGlobal(string name) =>
        name is "$LOAD_PATH" or "$:" or "$-I" or "$LOADED_FEATURES" or "$\"";

    private RubyRaisedException CreateReadOnlyGlobalError(string name, int offset) =>
        new(new RubyException(nameErrorClass, $"{name} is a read-only variable"), offset);

    private bool IsTruthy(RubyValue value) => value.Reference != nil && value.Reference != rubyFalse;

    public RubyObject Execute(string source)
    {
        using var script = Prepare(source);
        return script.Execute();
    }

    public RubyObject ExecuteFile(string path)
    {
        using var script = PrepareFile(path);
        return script.Execute();
    }

    public RubyObject ExecuteFileJson(string path)
    {
        using var script = PrepareFileJson(path);
        return script.Execute();
    }

    public sealed class PreparedScript : IDisposable
    {
        private Func<RubyObject>? execute;

        internal PreparedScript(Func<RubyObject> execute)
        {
            this.execute = execute;
        }

        public RubyObject Execute()
        {
            var run = execute ?? throw new ObjectDisposedException(nameof(PreparedScript));
            return run();
        }

        public void Dispose()
        {
            execute = null;
        }
    }

    private RubyValue ReadLocal(ExecutionFrame frame, LocalSlot slot)
    {
        var value = frame.Get(slot);
        return value.IsUnset ? nil : value;
    }

    private RubyValue InvokeMessage(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        in RubyCallContext context, RubyBlock? block)
    {
        return receiver.SendMessage(this, name, arguments, in context, block);
    }

    internal RubyClass GetLookupClass(RubyValue value) => value.Reference is RubyClass
        ? GetSingletonClass(value, offset: -1)
        : value.GetLookupClass(integerClass);

    private RubyValue CoerceDivision(RubyValue receiver, RubyValue operand, RubyBlock? block)
    {
        if (operand.Reference is not RubyRational right)
            return CoerceNumeric(receiver, operand, "/", bitwise: false);

        // numeric.c fix_divide constructs a reduced reciprocal only for tagged 1.
        return IsTaggedOne(receiver)
            ? CreateRational(right.Denominator, right.Numerator, block)
            : CoerceBinaryArithmetic(receiver, operand, "/", block);
    }

    private RubyValue CoerceNumeric(RubyValue receiver, RubyValue operand, string operation, bool bitwise)
    {
        if (coercionDepth >= MaximumCoercionDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        coercionDepth++;
        try
        {
            if (GetLookupClass(operand).FindMethod("coerce") is null)
                throw CannotCoerce();

            var pair = InvokeCoercionMessage(operand, "coerce", [receiver]);
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            if (bitwise && GetLookupClass(values[0]).FindMethod(operation) is null)
                throw CannotCoerce();

            return InvokeCoercionMessage(values[0], operation, [values[1]]);
        }
        finally
        {
            coercionDepth--;
        }

        RubyRaisedException CannotCoerce()
        {
            var name = bitwise && operand.Reference is RubyFloat
                ? ConvertToString(operand).Value : CoerceOperandName(operand);
            return ClassTypeError(-1, $"{name} can't be coerced into {receiver.GetClass(integerClass).Name}");
        }
    }

    private RubyRaisedException SystemStackError() =>
        new(new RubyException(systemStackErrorClass, "stack level too deep"), -1);

    // Ruby's numeric coercion protocol may invoke private methods; ordinary
    // Ruby sends remain visibility-checked.
    private RubyValue InvokeCoercionMessage(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments) =>
        receiver.SendMessage(this, name, arguments, new RubyCallContext(receiver, -1, AllowsPrivate: true));

    private string CoerceOperandName(RubyValue value) => value.Reference switch
    {
        var reference when reference == nil => "nil",
        var reference when reference == rubyTrue => "true",
        var reference when reference == rubyFalse => "false",
        RubySymbol symbol => symbol.EncodedName is null ? $":{symbol.Name}" : DescribeSymbol(symbol),
        _ => value.GetClass(integerClass).Name
    };

    private RubyValue ObjectHash(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);

        var hash = receiver.IsInteger
            ? RubyInteger.ValueHash(receiver)
            : RuntimeHelpers.GetHashCode(receiver.Reference!);
        return RubyValue.FromInteger(hash, integerClass);
    }

    private RubyString ConvertToString(RubyValue value)
    {
        if (value.Reference is RubyString text)
            return text;

        var method = GetLookupClass(value).FindMethod("to_s");
        return method?.Invoke(value, []).Reference as RubyString ?? new RubyString(stringClass, Describe(value));
    }

    private string Describe(RubyValue value)
    {
        var instance = value.ToObject(integerClass);
        if (instance is RubyClass rubyClass)
            return $"class {rubyClass.Name}";

        return instance == main ? "main" : $"#<{instance.Class.Name}:0x{RuntimeHelpers.GetHashCode(instance):x}>";
    }

    internal RubyRaisedException CreateUndefinedVariableOrMethodError(RubyValue receiver, string name, int offset) =>
        CreateNameError(offset, nameErrorClass, name, receiver.ToObject(integerClass),
            $"undefined local variable or method `{name}' for {Describe(receiver)}");

    internal RubyRaisedException CreateUndefinedMethodError(RubyValue receiver, string name, int offset) =>
        CreateNameError(offset, noMethodErrorClass, name, receiver.ToObject(integerClass),
            $"undefined method `{name}' for {Describe(receiver)}");

    internal RubyRaisedException CreatePrivateMethodError(RubyValue receiver, string name, int offset) =>
        CreateNameError(offset, noMethodErrorClass, name, receiver.ToObject(integerClass),
            $"private method `{name}' called for {Describe(receiver)}");

    private RubyRaisedException CreateNameError(int offset, RubyClass errorClass,
        string name, RubyObject receiver, string message)
    {
        if (injectEncodedSymbols.TryGetValue(name, out var symbol))
        {
            var display = RubyStringFormatter.Quote(symbol.EncodedName!)[1..^1];
            message = message.Replace(name, display, StringComparison.Ordinal);
            name = display;
        }
        return new(new RubyNameError(errorClass, message, name, receiver), offset);
    }

    private static string RequireUtf8(string? text, int offset) =>
        text ?? throw ErrorAt(offset, "Only UTF-8 text is supported.");

    private static RubyExecutionException ErrorAt(int offset, string message) =>
        new($"Byte {offset}: {message}");

    private sealed class BlockBreak(RubyValue value, BlockBoundary? target) : Exception
    {
        public RubyValue Value { get; } = value;
        public BlockBoundary? Target { get; } = target;
    }

    private sealed class ExecutionFrame(RubyValue self, int localCount, ExecutionFrame? parent = null,
        ConstantScope? constantScope = null, MethodInvocation? invocation = null, LambdaBoundary? lambdaBoundary = null,
        SourceContext? sourceContext = null, RubyMethodDefinitionPolicy? definitionPolicy = null, BlockBoundary? blockBoundary = null)
    {
        private readonly ExecutionFrame? outer = parent;
        private readonly RubyValue[] locals = localCount == 0 ? [] : new RubyValue[localCount];
        public RubyValue Self { get; } = self;
        public ConstantScope? ConstantScope { get; } = constantScope ?? parent?.ConstantScope;
        public MethodInvocation? Invocation { get; } = invocation ?? parent?.Invocation;
        public LambdaBoundary? LambdaBoundary { get; } = lambdaBoundary ?? parent?.LambdaBoundary;
        public SourceContext? SourceContext { get; } = sourceContext ?? parent?.SourceContext;
        public RubyMethodDefinitionPolicy? DefinitionPolicy { get; } = definitionPolicy ?? parent?.DefinitionPolicy;
        public BlockBoundary? BlockBoundary { get; set; } = blockBoundary ?? parent?.BlockBoundary;
        public int CurrentCallOffset { get; set; } = -1;
        public bool ReturnActive { get; set; }
        public ExecutionFrame MethodFrame
        {
            get
            {
                var frame = this;
                while (frame.outer is { } enclosing)
                    frame = enclosing;
                return frame;
            }
        }

        public RubyValue Get(LocalSlot slot) => FrameAt(slot.Depth).locals[slot.Index];

        public RubyValue Set(LocalSlot slot, RubyValue value) => FrameAt(slot.Depth).locals[slot.Index] = value;

        private ExecutionFrame FrameAt(int depth)
        {
            var frame = this;
            for (var i = 0; i < depth; i++)
                frame = frame.outer!;
            return frame;
        }
    }

    private sealed class BlockBoundary
    {
        public bool Active { get; set; } = true;
    }

    private sealed class LambdaBoundary
    {
        public bool Active { get; set; } = true;
    }
}

public sealed class RubyExecutionException(string message) : Exception(message);

public sealed record RubyInterpreterOptions
{
    public bool OptimizeRootLambdaExits { get; init; }
    public IReadOnlyList<string>? LoadPaths { get; init; }
}
