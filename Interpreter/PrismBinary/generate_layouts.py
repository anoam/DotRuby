"""Regenerate PrismLayouts.g.cs from the bundled Prism 1.6.0 serializer."""

from pathlib import Path
import re

here = Path(__file__).resolve().parent
prism = here.parents[1] / "Parser" / "Prism"
serializer = (prism / "src" / "serialize.c").read_text()
json_dumper = (prism / "src" / "node.c").read_text().split("pm_dump_json(", 1)[1]
ast = (prism / "include" / "prism" / "ast.h").read_text()

# Fields needed by the interpreter. All other fields are consumed without allocation.
retained = {
    "ProgramNode": "locals statements",
    "ClassNode": "locals constant_path superclass body",
    "ModuleNode": "locals constant_path body",
    "SuperNode": "arguments block",
    "ForwardingSuperNode": "block",
    "DefNode": "name receiver parameters body locals",
    "InstanceVariableReadNode": "name",
    "InstanceVariableWriteNode": "name value",
    "InstanceVariableOperatorWriteNode": "name value binary_operator",
    "ConstantReadNode": "name",
    "ConstantPathNode": "parent name",
    "ConstantWriteNode": "name value",
    "StatementsNode": "body",
    "AndNode": "left right",
    "OrNode": "left right",
    "CaseNode": "predicate conditions else_clause",
    "WhenNode": "conditions statements",
    "SplatNode": "expression",
    "DefinedNode": "value",
    "CaseMatchNode": "predicate conditions else_clause",
    "InNode": "pattern statements",
    "MatchPredicateNode": "value pattern",
    "MatchRequiredNode": "value pattern",
    "AlternationPatternNode": "left right",
    "CapturePatternNode": "value target",
    "PinnedVariableNode": "variable",
    "PinnedExpressionNode": "expression",
    "KeywordHashNode": "elements",
    "RequiredKeywordParameterNode": "name",
    "OptionalKeywordParameterNode": "name value",
    "KeywordRestParameterNode": "name",
    "HashNode": "elements",
    "AssocNode": "key value",
    "AssocSplatNode": "value",
    "ImplicitNode": "value",
    "HashPatternNode": "constant elements rest",
    "FindPatternNode": "constant left requireds right",
    "ArrayPatternNode": "constant requireds rest posts",
    "LocalVariableReadNode": "name depth",
    "LocalVariableAndWriteNode": "name depth value",
    "LocalVariableOrWriteNode": "name depth value",
    "InstanceVariableAndWriteNode": "name value",
    "InstanceVariableOrWriteNode": "name value",
    "LocalVariableWriteNode": "name depth value",
    "LocalVariableOperatorWriteNode": "name depth value binary_operator",
    "LocalVariableTargetNode": "name depth",
    "MultiWriteNode": "lefts rest rights value",
    "WhileNode": "predicate statements",
    "UntilNode": "predicate statements",
    "IfNode": "predicate statements subsequent",
    "UnlessNode": "predicate statements else_clause",
    "BreakNode": "arguments",
    "ReturnNode": "arguments",
    "YieldNode": "arguments",
    "RescueNode": "exceptions reference statements subsequent",
    "RescueModifierNode": "expression rescue_expression",
    "EnsureNode": "statements",
    "SymbolNode": "unescaped",
    "GlobalVariableReadNode": "name",
    "GlobalVariableWriteNode": "name value",
    "GlobalVariableOperatorWriteNode": "name value binary_operator",
    "GlobalVariableAndWriteNode": "name value",
    "GlobalVariableOrWriteNode": "name value",
    "InterpolatedSymbolNode": "parts",
    "NextNode": "arguments",
    "ArgumentsNode": "arguments",
    "InterpolatedStringNode": "parts",
    "EmbeddedStatementsNode": "statements",
    "ElseNode": "statements",
    "BeginNode": "statements rescue_clause else_clause ensure_clause",
    "ParenthesesNode": "body",
    "ArrayNode": "elements",
    "ForNode": "index collection statements",
    "CallNode": "name receiver arguments block message_loc call_operator_loc",
    "StringNode": "unescaped",
    "RangeNode": "left right",
    "IntegerNode": "value",
    "FloatNode": "value",
    "RationalNode": "numerator denominator",
    "ImaginaryNode": "numeric",
    "SingletonClassNode": "locals expression body",
    "BlockNode": "locals parameters body",
    "LambdaNode": "locals parameters body",
    "NumberedParametersNode": "maximum",
    "BlockParametersNode": "parameters",
    "ParametersNode": "requireds optionals posts keywords rest keyword_rest block",
    "OptionalParameterNode": "name value",
    "RestParameterNode": "name",
    "RequiredParameterNode": "name",
    **dict.fromkeys(("NilNode", "SelfNode", "TrueNode", "FalseNode", "RedoNode", "RetryNode",
                     "SourceFileNode", "SourceLineNode"), ""),
}

cases = dict(re.findall(r"case (PM_\w+_NODE): \{\n(.*?)\n        \}", serializer, re.S))
names = dict(re.findall(r'case (PM_\w+_NODE): \{\s*pm_buffer_append_string\(buffer, "{\\"type\\":\\"(\w+)\\"', json_dumper))
ids = {kind: int(number) for kind, number in re.findall(r"(PM_\w+_NODE) = (\d+)", ast)}
lines = []
for kind, number in sorted(ids.items(), key=lambda item: item[1]):
    assert number == len(lines) + 1
    name = names[kind]
    fields = []
    known = set()
    for line in cases[kind].splitlines():
        member = re.search(r'\)->(\w+)', line)
        field = member[1] if member else None
        if line.strip().startswith("if (") and field:
            code = "L" if "->" + field + ".start" in line else "O"
        elif "pm_sizet_to_u32" in line and "_size =" in line:
            code = "C" if field and f"->{field}.ids" in cases[kind] else "A"
        elif field and field in known:
            continue
        elif "pm_serialize_location(" in line:
            code = "l"
        elif "pm_serialize_node(" in line:
            code = "n"
        elif "pm_serialize_integer(" in line:
            code = "i"
        elif "pm_serialize_string(" in line:
            code = "s"
        elif "pm_buffer_append_double(" in line:
            code = "f"
        elif "pm_buffer_append_varuint(" in line and field:
            code = "c" if "pm_sizet_to_u32" in line else "v"
        elif "pm_buffer_append_byte(" in line and field:
            code = "b"
        elif "consume 4 bytes" in line:
            fields.append("d")
            continue
        else:
            assert not re.search(r"pm_(?:serialize_|buffer_append_)", line) or any(
                s in line for s in ("node->flags", "append_byte(buffer, 0)", "append_byte(buffer, 1)",
                                    "append_varuint(buffer, " + "locals_size")
            ) or re.search(r"append_varuint\(buffer, \w+_size\);", line), (kind, line)
            continue
        assert field is not None, (kind, line)
        known.add(field)
        fields.append(code + (":" + field if field in retained.get(name, "").split() else ""))

    assert set(retained.get(name, "").split()) <= known, (kind, known)
    capture = "true" if name in retained else "false"
    lines.append(f'        new("{name}", {capture}, "{" ".join(fields)}"),')

output = """// Generated by generate_layouts.py from the bundled Prism serializer.
#nullable enable

namespace DotRuby.Interpreter;

internal static class PrismLayouts
{
    public static readonly PrismLayout?[] Nodes =
    [
        null,
""" + "\n".join(lines) + """
    ];
}
"""
(here / "PrismLayouts.g.cs").write_text(output)
