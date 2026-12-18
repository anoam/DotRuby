using System.Numerics;
using System.Text;
using System.Text.Json;
using Parser;
using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public PreparedScript Prepare(string source) => Prepare(source, useJson: false, new SourceContext(null, false));

    public PreparedScript PrepareJson(string source) => Prepare(source, useJson: true, new SourceContext(null, true));

    public PreparedScript PrepareFile(string path) => PrepareFile(path, useJson: false);

    public PreparedScript PrepareFileJson(string path) => PrepareFile(path, useJson: true);

    public PreparedScript PrepareFile(string path, string source) =>
        Prepare(source, useJson: false, new SourceContext(CanonicalSourcePath(path), false));

    public PreparedScript PrepareFileJson(string path, string source) =>
        Prepare(source, useJson: true, new SourceContext(CanonicalSourcePath(path), true));

    public PreparedScript PrepareBytecode(string source, bool useJson = false) =>
        Prepare(source, useJson, new SourceContext(null, useJson));

    private PreparedScript PrepareFile(string path, bool useJson)
    {
        var sourcePath = CanonicalSourcePath(path);
        try
        {
            return useJson
                ? PrepareFileJson(sourcePath, File.ReadAllText(sourcePath))
                : PrepareFile(sourcePath, File.ReadAllText(sourcePath));
        }
        catch (DirectoryNotFoundException)
        {
            throw CreateLoadError($"cannot load such file -- {path}", path);
        }
        catch (FileNotFoundException)
        {
            throw CreateLoadError($"cannot load such file -- {path}", path);
        }
    }

    private PreparedScript Prepare(string source, bool useJson, SourceContext sourceContext)
    {
        PrismAstNode program;
        RubyEncodingKind sourceEncoding;
        try
        {
            if (useJson)
            {
                using var tree = JsonDocument.Parse(Parsing.ParseJsonChecked(source));
                program = PrismAstNode.FromJson(tree.RootElement)!;
                sourceEncoding = ParseSourceEncoding(tree.RootElement.GetProperty("source_encoding").GetString()!);
            }
            else
            {
                var reader = new PrismBinaryReader(Parsing.ParseBinaryChecked(source), Encoding.UTF8.GetBytes(source));
                program = reader.Read();
                sourceEncoding = reader.SourceEncoding;
            }
        }
        catch (PrismSyntaxException error)
        {
            throw new RubyRaisedException(new RubyException(syntaxErrorClass, error.Message), error.ByteOffset);
        }

        foreach (var identifier in program.StaticIdentifiers())
        {
            try { staticIdentifiers.Add(StrictUtf8.GetString(Encoding.Latin1.GetBytes(identifier))); }
            catch (DecoderFallbackException) { } // existing deferred invalid-name error
        }
        var scope = new Scope(program.Get<string[]>("locals"), parent: null, sourceEncoding, Encoding.UTF8.GetBytes(source));
        var plan = new ExecutionPlan(Prepare(program.Get<PrismAstNode>("statements"), scope), scope.Count);
        if (optimizer is not null)
        {
            plan = optimizer.Optimize(plan) ?? throw new InvalidDataException("Plan optimizer returned no plan.");
            if (plan.Body is null || plan.LocalCount < 0)
                throw new InvalidDataException("Plan optimizer returned an invalid program.");
        }

        var programCode = new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext)
            .Compile(plan.Body, plan.LocalCount);
        return new PreparedScript(() => ExecuteReturnBoundary(programCode, new ExecutionFrame(main, programCode.LocalCount,
                sourceContext: programCode.SourceContext))
            .ToObject(integerClass));
    }

    private static Expression Prepare(PrismAstNode node, Scope scope)
    {
        var type = node.Kind;
        if (type == "StatementsNode")
            return new Statements(PrepareChildren(node.Get<PrismAstNode[]>("body"), scope));

        if (type is "ConstantReadNode" or "ConstantPathNode")
            return PrepareConstantRead(node, scope);

        if (type == "ConstantWriteNode")
        {
            var name = ReadPrismString(node, "name");
            return name is null ? new Unsupported(node.Offset, "Only UTF-8 text is supported.") :
                new ConstantWrite(name, Prepare(node.Get<PrismAstNode>("value"), scope));
        }

        if (type is "ClassNode" or "ModuleNode")
        {
            var target = PrepareConstantRead(node.Get<PrismAstNode>("constant_path"), scope);
            if (target is not ConstantRead constant)
                return target;

            var classScope = new Scope(node.Get<string[]>("locals"), parent: null, scope.SourceEncoding, scope.SourceBytes);
            var body = PrepareOptional(node.Get<PrismAstNode?>("body"), classScope);
            if (type == "ModuleNode")
                return new ModuleDeclaration(constant, body, classScope.Count);

            var superclass = node.Get<PrismAstNode?>("superclass");
            return new ClassDeclaration(constant, superclass is null ? null : Prepare(superclass, scope),
                body, classScope.Count);
        }

        if (type == "SingletonClassNode")
        {
            var classScope = new Scope(node.Get<string[]>("locals"), parent: null, scope.SourceEncoding, scope.SourceBytes);
            return new SingletonClassDeclaration(node.Offset, Prepare(node.Get<PrismAstNode>("expression"), scope),
                PrepareOptional(node.Get<PrismAstNode?>("body"), classScope), classScope.Count);
        }

        if (type is "SuperNode" or "ForwardingSuperNode")
        {
            if (node.Get<PrismAstNode?>("block") is not null)
                return new Unsupported(node.Offset, "An explicit block on super is unsupported.");
            return new SuperCall(node.Offset, type == "SuperNode" ? PrepareArguments(node, scope) : null);
        }

        if (type == "DefNode")
        {
            if (node.Get<PrismAstNode?>("receiver") is not null)
                return new Unsupported(node.Offset, "Unsupported Ruby syntax: singleton method definition.");
            return PrepareMethodDefinition(node, scope);
        }

        if (type == "LambdaNode")
            return PrepareLambda(node, scope);

        if (type is "InstanceVariableAndWriteNode" or "InstanceVariableOrWriteNode")
        {
            var name = ReadPrismString(node, "name");
            if (name is null)
                return new Unsupported(node.Offset, "Only UTF-8 text is supported.");
            var value = Prepare(node.Get<PrismAstNode>("value"), scope);
            return new Logical(new InstanceVariableRead(name), new InstanceVariableWrite(node.Offset, name, value),
                Or: type == "InstanceVariableOrWriteNode");
        }

        if (type is "LocalVariableAndWriteNode" or "LocalVariableOrWriteNode")
        {
            var slot = scope.Resolve(node);
            var value = Prepare(node.Get<PrismAstNode>("value"), scope);
            return new Logical(new LocalRead(slot), new LocalWrite(slot, value), Or: type == "LocalVariableOrWriteNode");
        }

        if (type is "InstanceVariableReadNode" or "InstanceVariableWriteNode" or "InstanceVariableOperatorWriteNode")
        {
            var name = ReadPrismString(node, "name");
            if (name is null)
                return new Unsupported(node.Offset, "Only UTF-8 text is supported.");

            var read = new InstanceVariableRead(name);
            if (type == "InstanceVariableReadNode")
                return read;

            var value = Prepare(node.Get<PrismAstNode>("value"), scope);
            if (type == "InstanceVariableOperatorWriteNode")
                value = new Call(node.Offset, ReadPrismString(node, "binary_operator"), false, false, false,
                    read, [value], null);
            return new InstanceVariableWrite(node.Offset, name, value);
        }

        if (type == "LocalVariableReadNode")
            return new LocalRead(scope.Resolve(node));

        if (type == "MultiWriteNode")
        {
            var targets = node.Get<PrismAstNode[]>("lefts");
            if (node.Get<PrismAstNode?>("rest") is not null ||
                node.Get<PrismAstNode[]>("rights").Length != 0 ||
                targets.Any(target => target.Kind != "LocalVariableTargetNode"))
                return new Unsupported(node.Offset, "Multiple assignment requires fixed local variable targets.");

            return new LocalMultiWrite(node.Offset, targets.Select(scope.Resolve).ToArray(),
                Prepare(node.Get<PrismAstNode>("value"), scope));
        }

        if (type == "LocalVariableWriteNode")
        {
            var slot = scope.Resolve(node);
            var value = node.Get<PrismAstNode>("value");
            if (value.Kind == "LocalVariableReadNode")
                return new LocalCopy(slot, scope.Resolve(value));

            return new LocalWrite(slot, Prepare(value, scope));
        }

        if (type == "LocalVariableOperatorWriteNode")
            return new LocalOperatorWrite(node.Offset, ReadPrismString(node, "binary_operator"), scope.Resolve(node),
                Prepare(node.Get<PrismAstNode>("value"), scope));

        if (type is "AndNode" or "OrNode")
            return new Logical(Prepare(node.Get<PrismAstNode>("left"), scope),
                Prepare(node.Get<PrismAstNode>("right"), scope), Or: type == "OrNode");

        if (type == "CaseNode")
        {
            var subject = node.Get<PrismAstNode?>("predicate");
            return new Case(node.Offset, subject is null ? null : Prepare(subject, scope),
                node.Get<PrismAstNode[]>("conditions").Select(clause => new WhenClause(
                    clause.Get<PrismAstNode[]>("conditions").Select(condition => condition.Kind == "SplatNode"
                        ? new WhenCondition(PrepareOptional(condition.Get<PrismAstNode?>("expression"), scope), true)
                        : new WhenCondition(Prepare(condition, scope), false)).ToArray(),
                    PrepareOptional(clause.Get<PrismAstNode?>("statements"), scope))).ToArray(),
                PrepareOptional(node.Get<PrismAstNode?>("else_clause"), scope));
        }

        if (type is "CaseMatchNode" or "MatchPredicateNode" or "MatchRequiredNode")
            return PreparePatternCase(node, scope);

        if (type == "DefinedNode")
            return new Defined(Prepare(node.Get<PrismAstNode>("value"), scope));

        if (type == "WhileNode" || type == "UntilNode")
            return new ConditionalLoop(Prepare(node.Get<PrismAstNode>("predicate"), scope),
                PrepareOptional(node.Get<PrismAstNode?>("statements"), scope),
                Until: type == "UntilNode",
                BodyFirst: (node.Flags & PrismAstNode.BeginModifier) != 0);

        if (type == "IfNode" || type == "UnlessNode")
        {
            var unless = type == "UnlessNode";
            return new Conditional(Prepare(node.Get<PrismAstNode>("predicate"), scope),
                PrepareOptional(node.Get<PrismAstNode?>("statements"), scope),
                PrepareOptional(node.Get<PrismAstNode?>(unless ? "else_clause" : "subsequent"), scope),
                Negated: unless);
        }

        if (type == "BreakNode" || type == "NextNode")
            return new LoopControl(type == "BreakNode" ? LoopAction.Break : LoopAction.Next,
                PrepareArguments(node, scope));

        if (type == "RedoNode")
            return new LoopControl(LoopAction.Redo, []);

        if (type is "InterpolatedStringNode" or "InterpolatedSymbolNode")
            return PrepareInterpolation(node, scope);

        if (type == "EmbeddedStatementsNode" || type == "ElseNode")
            return PrepareOptional(node.Get<PrismAstNode?>("statements"), scope);

        if (type == "YieldNode")
            return new Yield(node.Offset, PrepareArguments(node, scope));
        if (type == "ReturnNode")
            return new MethodReturn(PrepareArguments(node, scope));
        if (type == "RetryNode")
            return new Retry();
        if (type is "GlobalVariableReadNode" or "GlobalVariableWriteNode" or "GlobalVariableOperatorWriteNode"
            or "GlobalVariableAndWriteNode" or "GlobalVariableOrWriteNode")
        {
            var name = ReadPrismString(node, "name");
            if (name is null)
                return new Unsupported(node.Offset, "Only UTF-8 text is supported.");
            // Special globals have runtime-defined behavior. Ordinary named globals use the runtime table.
            if (name == "$!" && type == "GlobalVariableReadNode")
                return new CurrentError();
            var loaderGlobal = IsReadOnlyLoaderGlobal(name);
            if (!loaderGlobal && name is not ("$/" or "$,") && (name.Length < 2 || !(char.IsLetter(name[1]) || name[1] == '_') ||
                name is "$stdout" or "$stderr" or "$stdin" or "$DEBUG" or "$VERBOSE")
            )
                return new Unsupported(node.Offset, $"Unsupported special global variable: {name}.");

            var read = new GlobalRead(name);
            if (type == "GlobalVariableReadNode")
                return read;

            var value = Prepare(node.Get<PrismAstNode>("value"), scope);
            if (type == "GlobalVariableOperatorWriteNode")
                value = new Call(node.Offset, ReadPrismString(node, "binary_operator"), false, false, false,
                    read, [value], null);
            var write = new GlobalWrite(name, value) { Offset = node.Offset };
            return type is "GlobalVariableAndWriteNode" or "GlobalVariableOrWriteNode"
                ? new Logical(read, write, Or: type == "GlobalVariableOrWriteNode") : write;
        }
        if (type == "RescueModifierNode")
            return new ProtectedBody(Prepare(node.Get<PrismAstNode>("expression"), scope),
                [new RescueClause([], null, Prepare(node.Get<PrismAstNode>("rescue_expression"), scope))], null, null);
        if (type == "BeginNode")
            return PrepareProtectedBody(node, scope);

        if (type == "ParenthesesNode")
            return PrepareOptional(node.Get<PrismAstNode?>("body"), scope);

        if (type is "HashNode" or "KeywordHashNode")
        {
            var entries = node.Get<PrismAstNode[]>("elements");
            return new HashLiteral(entries.Select(entry => new HashEntry(
                entry.Kind == "AssocSplatNode" ? null : Prepare(entry.Get<PrismAstNode>("key"), scope),
                PrepareOptional(entry.Get<PrismAstNode?>("value"), scope), entry.Offset)).ToArray(), Keywords: type == "KeywordHashNode");
        }

        if (type == "ImplicitNode")
            return Prepare(node.Get<PrismAstNode>("value"), scope);

        if (type == "RangeNode")
            return new RangeLiteral(node.Offset, PrepareOptional(node.Get<PrismAstNode?>("left"), scope),
                PrepareOptional(node.Get<PrismAstNode?>("right"), scope), (node.Flags & 4) != 0);

        if (type == "ArrayNode")
            return new ArrayExpression(node.Get<PrismAstNode[]>("elements").Select(element =>
                PrepareExpandable(element, scope)).ToArray());

        if (type == "ForNode")
        {
            var index = node.Get<PrismAstNode>("index");
            if (index.Kind == "LocalVariableTargetNode")
                return new ForLoop(node.Offset, scope.Resolve(index), Prepare(node.Get<PrismAstNode>("collection"), scope),
                    PrepareOptional(node.Get<PrismAstNode?>("statements"), scope));
        }

        if (type == "CallNode")
        {
            var receiver = node.Get<PrismAstNode?>("receiver");
            var block = node.Get<PrismAstNode?>("block");
            if (block is not null && block.Kind != "BlockNode")
                return new Unsupported(node.Offset, "Block argument forwarding is unsupported.");

            var flags = node.Flags;
            return new Call(node.Offset, ReadPrismString(node, "name"),
                SafeNavigation: (flags & PrismAstNode.SafeNavigation) != 0,
                AllowsPrivate: (flags & PrismAstNode.IgnoreVisibility) != 0,
                VariableCall: (flags & PrismAstNode.VariableCall) != 0,
                receiver is null ? null : Prepare(receiver, scope),
                PrepareArguments(node, scope), block is null ? null : PrepareBlock(block, scope))
            {
                AttributeWrite = (flags & PrismAstNode.AttributeWrite) != 0
            };
        }

        if (type == "StringNode")
        {
            var bytes = ReadPrismBytes(node, "unescaped");
            var encoding = StringEncoding(node, scope);
            return encoding == RubyEncodingKind.Utf8 && TryDecodeUtf8(bytes, out var text)
                ? new StringLiteral(text) : new EncodedStringLiteral(bytes, encoding);
        }

        if (type == "SymbolNode")
        {
            var name = ReadPrismString(node, "unescaped");
            return name is null ? new Unsupported(node.Offset, "Only UTF-8 text is supported.") : new SymbolLiteral(name);
        }

        if (type == "IntegerNode")
        {
            var value = node.Get<BigInteger>("value");
            return RubyValue.TryCreateSmallInteger(value, out var small)
                ? new SmallIntegerLiteral(small.SmallInteger)
                : new IntegerLiteral(value);
        }

        if (type == "FloatNode")
            return new FloatLiteral(node.Get<double>("value"));

        if (type == "RationalNode")
        {
            var numerator = node.Get<BigInteger>("numerator");
            // Prism 1.6 counts fractional separators in the decimal scale.
            // It may already have reduced the pair (1.2_5r becomes 1/8),
            // so restore the missing factor on the numerator.
            var source = scope.SourceBytes.AsSpan(node.Offset);
            var token = source[..source.IndexOf((byte)'r')];
            var point = token.IndexOf((byte)'.');
            var separators = point < 0 ? 0 : token[(point + 1)..].Count((byte)'_');
            if (separators > 0)
                numerator *= BigInteger.Pow(10, separators);
            return new RationalLiteral(numerator, node.Get<BigInteger>("denominator"));
        }

        if (type == "SelfNode")
            return new Intrinsic(IntrinsicValue.Self);
        if (type == "TrueNode")
            return new Intrinsic(IntrinsicValue.True);
        if (type == "FalseNode")
            return new Intrinsic(IntrinsicValue.False);
        if (type == "NilNode")
            return new Intrinsic(IntrinsicValue.Nil);

        // Unsupported nodes still fail when reached, after any preceding side effects.
        return new Unsupported(node.Offset, $"Unsupported Ruby syntax: {type}.");
    }

    private static Expression PrepareMethodDefinition(PrismAstNode node, Scope outerScope)
    {
        var name = ReadPrismString(node, "name");
        if (name is null)
            return new Unsupported(node.Offset, "Only UTF-8 text is supported.");

        var methodScope = new Scope(node.Get<string[]>("locals"), parent: null, outerScope.SourceEncoding, outerScope.SourceBytes);
        var parameters = PrepareMethodParameters(node.Get<PrismAstNode?>("parameters"), methodScope);
        return parameters is null ? new Unsupported(node.Offset, "Unsupported method parameters.") :
            new MethodDefinition(name, PrepareOptional(node.Get<PrismAstNode?>("body"), methodScope),
                methodScope.Count, parameters);
    }

    private static Expression PreparePatternCase(PrismAstNode node, Scope scope)
    {
        var clauses = new List<PatternClause>();
        Expression? alternative = null;
        PrismAstNode subject;
        if (node.Kind == "CaseMatchNode")
        {
            subject = node.Get<PrismAstNode>("predicate");
            foreach (var clause in node.Get<PrismAstNode[]>("conditions"))
            {
                var syntax = clause.Get<PrismAstNode>("pattern");
                Expression? guard = null;
                var negated = syntax.Kind == "UnlessNode";
                if (syntax.Kind is "IfNode" or "UnlessNode")
                {
                    guard = Prepare(syntax.Get<PrismAstNode>("predicate"), scope);
                    syntax = syntax.Get<PrismAstNode>("statements").Get<PrismAstNode[]>("body")[0];
                }

                clauses.Add(new PatternClause(PreparePattern(syntax, scope), guard, negated,
                    PrepareOptional(clause.Get<PrismAstNode?>("statements"), scope)));
            }

            if (node.Get<PrismAstNode?>("else_clause") is { } otherwise)
                alternative = Prepare(otherwise, scope);
        }
        else
        {
            subject = node.Get<PrismAstNode>("value");
            var predicate = node.Kind == "MatchPredicateNode";
            clauses.Add(new PatternClause(PreparePattern(node.Get<PrismAstNode>("pattern"), scope), null, false,
                new Intrinsic(predicate ? IntrinsicValue.True : IntrinsicValue.Nil)));
            if (predicate)
                alternative = new Intrinsic(IntrinsicValue.False);
        }

        return new PatternCase(node.Offset, Prepare(subject, scope), clauses.ToArray(), alternative);
    }

    private static Pattern PreparePattern(PrismAstNode node, Scope scope) => node.Kind switch
    {
        "ParenthesesNode" => PreparePattern(node.Get<PrismAstNode>("body"), scope),
        "StatementsNode" when node.Get<PrismAstNode[]>("body").Length == 1 =>
            PreparePattern(node.Get<PrismAstNode[]>("body")[0], scope),
        "LocalVariableTargetNode" => new BindingPattern(scope.Resolve(node)),
        "CapturePatternNode" => new BindingPattern(scope.Resolve(node.Get<PrismAstNode>("target")),
            PreparePattern(node.Get<PrismAstNode>("value"), scope)),
        "AlternationPatternNode" => new EitherPattern(PreparePattern(node.Get<PrismAstNode>("left"), scope),
            PreparePattern(node.Get<PrismAstNode>("right"), scope)),
        "PinnedVariableNode" => new ValuePattern(Prepare(node.Get<PrismAstNode>("variable"), scope)),
        "PinnedExpressionNode" => new ValuePattern(Prepare(node.Get<PrismAstNode>("expression"), scope)),
        "ImplicitNode" => PreparePattern(node.Get<PrismAstNode>("value"), scope),
        "FindPatternNode" => new FindPattern(
            node.Get<PrismAstNode?>("constant") is { } findType ? Prepare(findType, scope) : null,
            PreparePattern(node.Get<PrismAstNode>("left"), scope),
            node.Get<PrismAstNode[]>("requireds").Select(item => PreparePattern(item, scope)).ToArray(),
            PreparePattern(node.Get<PrismAstNode>("right"), scope)),
        "HashPatternNode" => PrepareHashPattern(node, scope),
        "ArrayPatternNode" => new SequencePattern(
            node.Get<PrismAstNode?>("constant") is { } type ? Prepare(type, scope) : null,
            node.Get<PrismAstNode[]>("requireds").Select(item => PreparePattern(item, scope)).ToArray(),
            node.Get<PrismAstNode?>("rest") is { } rest ? PreparePattern(rest, scope) : null,
            node.Get<PrismAstNode[]>("posts").Select(item => PreparePattern(item, scope)).ToArray()),
        "SplatNode" => node.Get<PrismAstNode?>("expression") is { } target
            ? PreparePattern(target, scope) : new IgnorePattern(),
        "ImplicitRestNode" => new IgnorePattern(),
        _ => new ValuePattern(Prepare(node, scope))
    };

    private static HashPattern PrepareHashPattern(PrismAstNode node, Scope scope)
    {
        var rest = node.Get<PrismAstNode?>("rest");
        var capture = rest?.Kind == "AssocSplatNode" ? rest.Get<PrismAstNode?>("value") : null;
        var entries = node.Get<PrismAstNode[]>("elements").Select(entry => new HashPatternEntry(
            Prepare(entry.Get<PrismAstNode>("key"), scope), PreparePattern(entry.Get<PrismAstNode>("value"), scope))).ToArray();
        return new HashPattern(node.Get<PrismAstNode?>("constant") is { } type ? Prepare(type, scope) : null,
            entries, capture is null ? null : PreparePattern(capture, scope),
            rest?.Kind == "NoKeywordsParameterNode" || (entries.Length == 0 && rest is null));
    }

    private static Expression PrepareInterpolation(PrismAstNode node, Scope scope)
    {
        var nodes = node.Get<PrismAstNode[]>("parts");
        // Prism represents adjacent quoted strings as an interpolation whose
        // first child starts at the parent's opening byte. A real interpolation
        // has its first fragment after the quote/heredoc opener instead.
        var adjacent = nodes.Length != 0 && nodes[0].Offset == node.Offset;
        var parts = new List<Expression>();
        foreach (var part in nodes)
        {
            if (adjacent)
            {
                var prepared = Prepare(part, scope);
                if (part.Kind == "StringNode" && ReadPrismBytes(part, "unescaped").Length == 0)
                    continue; // parse.y's empty lexical string contributes no node.
                if (prepared is InterpolatedString { Symbol: false } interpolation)
                {
                    foreach (var fragment in interpolation.Parts)
                        AppendInterpolationPart(parts, fragment);
                }
                else
                    AppendInterpolationPart(parts, prepared);
                continue;
            }

            if (part.Kind == "EmbeddedStatementsNode" &&
                part.Get<PrismAstNode?>("statements") is { } statements &&
                statements.Get<PrismAstNode[]>("body") is [var value] &&
                value.Kind is "StringNode" or "InterpolatedStringNode" &&
                InterpolationLiteralPrefix(scope.SourceBytes.AsSpan(part.Offset + 2, value.Offset - part.Offset - 2)))
            {
                // new_evstr folds a direct STR and leaves a direct DSTR as a
                // string-valued expression. Keep wrappers and arbitrary
                // Statements dynamic, even when their final value is empty.
                AppendInterpolationPart(parts, Prepare(value, scope));
            }
            else
                AppendInterpolationPart(parts, Prepare(part, scope));
        }

        if (adjacent)
        {
            if (parts.Count == 0)
                return scope.SourceEncoding == RubyEncodingKind.Utf8 ? new StringLiteral("") :
                    new EncodedStringLiteral(ReadOnlyMemory<byte>.Empty, scope.SourceEncoding);
            // A folded interpolation still has DSTR syntax in MRI. Only a
            // sequence of lexical strings can qualify for literal freeze.
            if (parts is [StringLiteral or EncodedStringLiteral] && nodes.All(part => part.Kind == "StringNode"))
                return parts[0];
        }
        return new InterpolatedString(parts.ToArray(), Symbol: node.Kind == "InterpolatedSymbolNode")
            { Encoding = scope.SourceEncoding };
    }

    private static void AppendInterpolationPart(List<Expression> parts, Expression part)
    {
        if (parts.Count != 0 && LiteralBytes(parts[^1]) is { } left && LiteralBytes(part) is { } right)
        {
            var encoding = left.Encoding;
            // All supported encodings are ASCII compatible. The native parser
            // merges adjacent literal fragments before compiling interpolation.
            if (left.Encoding != right.Encoding && right.Bytes.Any(value => value >= 128))
            {
                if (left.Bytes.Any(value => value >= 128))
                {
                    parts.Add(part); // Preserve an incompatible pair for the existing error boundary.
                    return;
                }
                encoding = right.Encoding;
            }
            var bytes = new byte[checked(left.Bytes.Length + right.Bytes.Length)];
            left.Bytes.CopyTo(bytes, 0);
            right.Bytes.CopyTo(bytes, left.Bytes.Length);
            parts[^1] = encoding == RubyEncodingKind.Utf8 && TryDecodeUtf8(bytes, out var text)
                ? new StringLiteral(text) : new EncodedStringLiteral(bytes, encoding);
        }
        else
            parts.Add(part);
    }

    private static (byte[] Bytes, RubyEncodingKind Encoding)? LiteralBytes(Expression expression) => expression switch
    {
        StringLiteral literal => (Encoding.UTF8.GetBytes(literal.Value), RubyEncodingKind.Utf8),
        EncodedStringLiteral literal => (literal.Bytes.ToArray(), literal.Encoding),
        _ => null
    };

    private static bool InterpolationLiteralPrefix(ReadOnlySpan<byte> prefix)
    {
        // AST locations are UTF-8 byte offsets in both Prism transports. A
        // leading semicolon creates a BEGIN in parse.y, unlike whitespace,
        // line continuations and comments (including semicolons in comments).
        for (var i = 0; i < prefix.Length; i++)
        {
            var current = prefix[i];
            if (current is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\v' or (byte)'\f')
                continue;
            if (current == '#')
            {
                while (i < prefix.Length && prefix[i] != '\n') i++;
                continue;
            }
            if (current == '\\' && i + 1 < prefix.Length && prefix[i + 1] == '\n')
            {
                i++;
                continue;
            }
            if (current == '\\' && i + 2 < prefix.Length && prefix[i + 1] == '\r' && prefix[i + 2] == '\n')
            {
                i += 2;
                continue;
            }
            if (current == '=' && (i == 0 || prefix[i - 1] == '\n') && EmbeddedDocumentDirective(prefix[i..], "=begin"u8))
            {
                while (i < prefix.Length && !(prefix[i] == '=' && (i == 0 || prefix[i - 1] == '\n') &&
                           EmbeddedDocumentDirective(prefix[i..], "=end"u8))) i++;
                while (i < prefix.Length && prefix[i] != '\n') i++;
                continue;
            }
            return false;
        }
        return true;
    }

    private static bool EmbeddedDocumentDirective(ReadOnlySpan<byte> text, ReadOnlySpan<byte> directive) =>
        text.StartsWith(directive) && (text.Length == directive.Length ||
            text[directive.Length] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\v' or (byte)'\f');

    private static Expression PrepareProtectedBody(PrismAstNode node, Scope scope)
    {
        var body = PrepareOptional(node.Get<PrismAstNode?>("statements"), scope);
        var rescue = node.Get<PrismAstNode?>("rescue_clause");
        var alternative = node.Get<PrismAstNode?>("else_clause");
        var ensure = node.Get<PrismAstNode?>("ensure_clause");
        if (rescue is null && ensure is null && alternative is null)
            return body;

        var clauses = new List<RescueClause>();
        for (; rescue is not null; rescue = rescue.Get<PrismAstNode?>("subsequent"))
        {
            var target = rescue.Get<PrismAstNode?>("reference");
            var types = rescue.Get<PrismAstNode[]>("exceptions");
            if ((target is not null && target.Kind != "LocalVariableTargetNode") ||
                types.Any(candidate => candidate.Kind == "SplatNode"))
                return new Unsupported(rescue.Offset, "Unsupported rescue target or splat.");
            clauses.Add(new RescueClause(PrepareChildren(types, scope),
                target is null ? null : scope.Resolve(target),
                PrepareOptional(rescue.Get<PrismAstNode?>("statements"), scope)));
        }

        return new ProtectedBody(body, clauses.ToArray(),
            alternative is null ? null : Prepare(alternative, scope),
            ensure is null ? null : PrepareOptional(ensure.Get<PrismAstNode?>("statements"), scope));
    }

    private static Expression PrepareConstantRead(PrismAstNode node, Scope scope)
    {
        var name = ReadPrismString(node, "name");
        if (name is null)
            return new Unsupported(node.Offset, "Only UTF-8 text is supported.");

        var qualified = node.Kind == "ConstantPathNode";
        var parent = qualified ? node.Get<PrismAstNode?>("parent") : null;
        return new ConstantRead(node.Offset, name, qualified, parent is null ? null : Prepare(parent, scope));
    }

    private static BlockPlan PrepareBlock(PrismAstNode node, Scope outerScope)
    {
        var scope = new Scope(node.Get<string[]>("locals"), outerScope, outerScope.SourceEncoding, outerScope.SourceBytes);
        var parameters = node.Get<PrismAstNode?>("parameters");
        var slots = Array.Empty<LocalSlot>();
        var body = node.Get<PrismAstNode?>("body");
        if (parameters is not null)
        {
            var type = parameters.Kind;
            if (type == "NumberedParametersNode")
            {
                slots = Enumerable.Range(1, parameters.Get<int>("maximum"))
                    .Select(index => scope.Resolve($"_{index}", 0)).ToArray();
            }
            else if (type == "BlockParametersNode")
            {
                var required = PrepareRequiredParameters(parameters.Get<PrismAstNode?>("parameters"), scope);
                if (required is null)
                    return new BlockPlan(new Unsupported(node.Offset, "Unsupported block parameters."), scope.Count, []);
                slots = required;
            }
            else
            {
                return new BlockPlan(new Unsupported(node.Offset, "Unsupported block parameters."), scope.Count, []);
            }
        }
        return new BlockPlan(PrepareOptional(body, scope), scope.Count, slots);
    }

    private static Expression PrepareLambda(PrismAstNode node, Scope outerScope)
    {
        var scope = new Scope(node.Get<string[]>("locals"), outerScope, outerScope.SourceEncoding, outerScope.SourceBytes);
        var signature = node.Get<PrismAstNode?>("parameters");
        if (signature?.Kind == "BlockParametersNode")
            signature = signature.Get<PrismAstNode?>("parameters");
        var parameters = PrepareRequiredParameters(signature, scope);
        return parameters is null
            ? new Unsupported(node.Offset, "Unsupported lambda parameters.")
            : new LambdaPlan(PrepareOptional(node.Get<PrismAstNode?>("body"), scope), scope.Count, parameters);
    }

    private static PositionalParameters? PrepareMethodParameters(PrismAstNode? signature, Scope scope)
    {
        if (signature is null)
            return new PositionalParameters([], [], false, null, [], [], false, null, false);
        if (signature.Kind != "ParametersNode" ||
            signature.Get<PrismAstNode?>("block") is not null)
            return null;

        var required = signature.Get<PrismAstNode[]>("requireds");
        var post = signature.Get<PrismAstNode[]>("posts");
        var rest = signature.Get<PrismAstNode?>("rest");
        if (required.Concat(post).Any(node => node.Kind != "RequiredParameterNode") ||
            rest is { Kind: not "RestParameterNode" })
            return null;

        LocalSlot Slot(PrismAstNode node) => scope.Resolve(node.Get<string>("name"), 0);

        var keywordRest = signature.Get<PrismAstNode?>("keyword_rest");
        if (keywordRest is { Kind: not ("KeywordRestParameterNode" or "NoKeywordsParameterNode") })
            return null;
        var keywords = signature.Get<PrismAstNode[]>("keywords").Select(node => new KeywordParameter(
            ReadPrismString(node, "name") ?? throw ErrorAt(node.Offset, "Only UTF-8 text is supported."),
            Slot(node), node.Kind == "OptionalKeywordParameterNode" ?
                Prepare(node.Get<PrismAstNode>("value"), scope) : null)).ToArray();

        return new PositionalParameters(required.Select(Slot).ToArray(),
            signature.Get<PrismAstNode[]>("optionals").Select(node => new DefaultParameter(
                Slot(node), Prepare(node.Get<PrismAstNode>("value"), scope))).ToArray(),
            rest is not null, rest?.Get<string?>("name") is null ? null : Slot(rest), post.Select(Slot).ToArray(),
            keywords, keywordRest?.Kind == "KeywordRestParameterNode",
            keywordRest is { Kind: "KeywordRestParameterNode" } && keywordRest.Get<string?>("name") is not null
                ? Slot(keywordRest) : null, keywordRest?.Kind == "NoKeywordsParameterNode");
    }

    private static LocalSlot[]? PrepareRequiredParameters(PrismAstNode? signature, Scope scope)
    {
        if (signature is null)
            return [];

        var required = signature.Get<PrismAstNode[]>("requireds");
        if (signature.Get<PrismAstNode[]>("optionals").Length != 0 ||
            signature.Get<PrismAstNode[]>("posts").Length != 0 ||
            signature.Get<PrismAstNode[]>("keywords").Length != 0 ||
            signature.Get<PrismAstNode?>("rest") is not null ||
            signature.Get<PrismAstNode?>("keyword_rest") is not null ||
            signature.Get<PrismAstNode?>("block") is not null ||
            required.Any(parameter => parameter.Kind != "RequiredParameterNode"))
            return null;

        return required.Select(parameter => scope.Resolve(parameter.Get<string>("name"), 0)).ToArray();
    }

    private static Expression PrepareOptional(PrismAstNode? node, Scope scope) =>
        node is null ? new Intrinsic(IntrinsicValue.Nil) : Prepare(node, scope);

    private static Expression[] PrepareArguments(PrismAstNode node, Scope scope)
    {
        var arguments = node.Get<PrismAstNode?>("arguments");
        return arguments is null ? [] :
            arguments.Get<PrismAstNode[]>("arguments").Select(argument => PrepareExpandable(argument, scope)).ToArray();
    }

    private static Expression PrepareExpandable(PrismAstNode node, Scope scope) =>
        node.Kind == "SplatNode" && node.Get<PrismAstNode?>("expression") is { } operand
            ? new ArraySplat(node.Offset, Prepare(operand, scope)) : Prepare(node, scope);

    private static Expression[] PrepareChildren(PrismAstNode[] nodes, Scope scope)
    {
        var expressions = new Expression[nodes.Length];
        var index = 0;
        foreach (var node in nodes)
            expressions[index++] = Prepare(node, scope);
        return expressions;
    }

    private static string? ReadPrismString(PrismAstNode node, string property)
    {
        // Both transports retain the original bytes in a Latin-1 spelling.
        var bytes = Encoding.Latin1.GetBytes(node.Get<string>(property));
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            // Keep invalid text in the plan as a deferred error so skipped expressions stay skipped.
            return null;
        }
    }

    private static byte[] ReadPrismBytes(PrismAstNode node, string property) =>
        Encoding.Latin1.GetBytes(node.Get<string>(property));

    private static bool TryDecodeUtf8(byte[] bytes, out string text)
    {
        try
        {
            text = StrictUtf8.GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }

    private static RubyEncodingKind StringEncoding(PrismAstNode node, Scope scope) =>
        (node.Flags & PrismAstNode.ForcedUtf8Encoding) != 0 ? RubyEncodingKind.Utf8 :
        (node.Flags & PrismAstNode.ForcedBinaryEncoding) != 0 ? RubyEncodingKind.Ascii8Bit : scope.SourceEncoding;

    // Both Prism transports now carry the parser's authoritative source tag.
    // This stage deliberately accepts the three encodings represented by the
    // byte-string runtime and rejects other parser encodings at preparation.
    private static RubyEncodingKind ParseSourceEncoding(string source)
    {
        return source.ToUpperInvariant() switch
        {
            "UTF-8" or "UTF8" => RubyEncodingKind.Utf8,
            "US-ASCII" or "US_ASCII" => RubyEncodingKind.UsAscii,
            "ASCII-8BIT" or "ASCII_8BIT" or "BINARY" => RubyEncodingKind.Ascii8Bit,
            _ => throw new RubyExecutionException("Only UTF-8, US-ASCII, and ASCII-8BIT source encodings are supported.")
        };
    }

    private sealed class Scope
    {
        private readonly Dictionary<string, int> slots = new(StringComparer.Ordinal);
        private readonly Scope? parent;

        public Scope(string[] names, Scope? parent, RubyEncodingKind sourceEncoding, byte[] sourceBytes)
        {
            this.parent = parent;
            SourceEncoding = sourceEncoding;
            SourceBytes = sourceBytes;
            foreach (var name in names)
                slots.Add(name, slots.Count);
        }

        public int Count => slots.Count;
        public RubyEncodingKind SourceEncoding { get; }
        public byte[] SourceBytes { get; }

        public LocalSlot Resolve(PrismAstNode node) =>
            Resolve(node.Get<string>("name"), node.Get<int>("depth"));

        public LocalSlot Resolve(string name, int depth)
        {
            var scope = this;
            for (var i = 0; i < depth; i++)
                scope = scope.parent!;

            return new LocalSlot(depth, scope.slots[name]);
        }
    }
}
