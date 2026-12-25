#include "prism.h"

enum {
    DOTRUBY_PARSE_OK = 0,
    DOTRUBY_PARSE_SYNTAX_ERROR = 1,
    DOTRUBY_PARSE_OUT_OF_MEMORY = 2,
    DOTRUBY_PARSE_UNKNOWN_ENCODING = 3,
    DOTRUBY_PARSE_INVALID_SCOPES = 4
};

static void
append_unknown_encoding(pm_buffer_t *buffer, const pm_parser_t *parser,
                        const pm_location_t *location) {
    // The fallback diagnostic may stop at a non-ASCII byte or at an opening
    // quote. Prefer Prism's parsed magic-comment value when it identifies it.
    for (const pm_list_node_t *node = parser->magic_comment_list.head; node != NULL; node = node->next) {
        const pm_magic_comment_t *comment = (const pm_magic_comment_t *) node;
        if (comment->value_start == location->start ||
            (*location->start == '"' && comment->value_start == location->start + 1)) {
            pm_buffer_append_string(buffer, (const char *) comment->value_start, comment->value_length);
            return;
        }
    }

    pm_buffer_append_string(buffer, (const char *) location->start,
                            (size_t) (location->end - location->start));
}

// The output is the requested AST format, a UTF-8 syntax diagnostic, or the
// raw encoding label from an eval source with an invalid magic comment.
// The caller owns the output and releases it with dotruby_prism_free.
static int
parse_checked(const uint8_t *source, size_t source_length,
              const pm_options_t *options, char **output, size_t *output_length,
              size_t *error_offset, bool binary, const char **source_encoding) {
    *output = NULL;
    *output_length = 0;
    *error_offset = 0;

    pm_buffer_t buffer;
    if (!pm_buffer_init(&buffer)) return DOTRUBY_PARSE_OUT_OF_MEMORY;

    pm_parser_t parser;
    pm_parser_init(&parser, source, source_length, options);
    pm_node_t *root = pm_parse(&parser);
    if (source_encoding != NULL) *source_encoding = parser.encoding->name;

    int status = DOTRUBY_PARSE_OK;
    const pm_diagnostic_t *error = (const pm_diagnostic_t *) parser.error_list.head;
    if (error != NULL) {
        *error_offset = (size_t) (error->location.start - source);
        if (source_encoding != NULL && error->diag_id == PM_ERR_INVALID_ENCODING_MAGIC_COMMENT) {
            status = DOTRUBY_PARSE_UNKNOWN_ENCODING;
            append_unknown_encoding(&buffer, &parser, &error->location);
        } else {
            status = DOTRUBY_PARSE_SYNTAX_ERROR;
            pm_buffer_append_string(&buffer, error->message, strlen(error->message));
        }
    } else if (binary) {
        pm_serialize(&parser, root, &buffer);
    } else {
        pm_dump_json(&buffer, &parser, root);
        // pm_dump_json emits one root object. Add transport metadata without
        // changing Prism's node schema so JSON and binary share source tags.
        if (buffer.length > 0 && buffer.value[buffer.length - 1] == '}') {
            buffer.length--;
            pm_buffer_append_string(&buffer, ",\"source_encoding\":\"", 20);
            pm_buffer_append_string(&buffer, parser.encoding->name, strlen(parser.encoding->name));
            pm_buffer_append_string(&buffer, "\"}", 2);
        }
    }

    *output = pm_buffer_value(&buffer);
    *output_length = pm_buffer_length(&buffer);
    pm_node_destroy(&parser, root);
    pm_parser_free(&parser);
    return status;
}

PRISM_EXPORTED_FUNCTION int
dotruby_prism_parse_json(const uint8_t *source, size_t length,
                        char **output, size_t *output_length, size_t *error_offset) {
    return parse_checked(source, length, NULL, output, output_length, error_offset, false, NULL);
}

PRISM_EXPORTED_FUNCTION int
dotruby_prism_parse_binary(const uint8_t *source, size_t length,
                          char **output, size_t *output_length, size_t *error_offset) {
    return parse_checked(source, length, NULL, output, output_length, error_offset, true, NULL);
}

PRISM_EXPORTED_FUNCTION int
dotruby_prism_parse_encoded(const uint8_t *source, size_t length, const char *encoding,
                            int binary, int in_method, char **output, size_t *output_length,
                            size_t *error_offset, const char **source_encoding) {
    *source_encoding = NULL;
    pm_options_t options = {0};
    pm_options_encoding_set(&options, encoding);
    // An empty scope permits method-context syntax such as yield without importing caller locals.
    if (in_method && !pm_options_scopes_init(&options, 1)) {
        *output = NULL;
        *output_length = 0;
        *error_offset = 0;
        return DOTRUBY_PARSE_OUT_OF_MEMORY;
    }
    int status = parse_checked(source, length, &options, output, output_length, error_offset,
                               binary != 0, source_encoding);
    pm_options_free(&options);
    return status;
}

static bool
read_scope_size(const uint8_t **data, size_t *remaining, uint32_t *value) {
    if (*remaining < 4) return false;
    const uint8_t *bytes = *data;
    *value = (uint32_t) bytes[0] | (uint32_t) bytes[1] << 8 |
             (uint32_t) bytes[2] << 16 | (uint32_t) bytes[3] << 24;
    *data += 4;
    *remaining -= 4;
    return true;
}

// The payload contains a scope count, then for each scope a name count and
// the length and original bytes of each name, with little-endian sizes.
static int
read_eval_scopes(pm_options_t *options, const uint8_t *data, size_t remaining) {
    uint32_t count;
    if (!read_scope_size(&data, &remaining, &count) || count == 0 || count > remaining / 4) {
        return DOTRUBY_PARSE_INVALID_SCOPES;
    }

    if (!pm_options_scopes_init(options, count)) {
        options->scopes_count = 0;
        return DOTRUBY_PARSE_OUT_OF_MEMORY;
    }

    for (size_t i = 0; i < count; i++) {
        uint32_t locals;
        if (!read_scope_size(&data, &remaining, &locals) || locals > remaining / 4) {
            return DOTRUBY_PARSE_INVALID_SCOPES;
        }
        if (locals == 0) continue;

        pm_options_scope_t *scope = &options->scopes[i];
        if (!pm_options_scope_init(scope, locals)) {
            scope->locals_count = 0;
            return DOTRUBY_PARSE_OUT_OF_MEMORY;
        }
        for (size_t j = 0; j < locals; j++) {
            uint32_t length;
            if (!read_scope_size(&data, &remaining, &length) || length == 0 || length > remaining) {
                return DOTRUBY_PARSE_INVALID_SCOPES;
            }
            pm_string_constant_init(&scope->locals[j], (const char *) data, length);
            data += length;
            remaining -= length;
        }
    }

    return remaining == 0 ? DOTRUBY_PARSE_OK : DOTRUBY_PARSE_INVALID_SCOPES;
}

PRISM_EXPORTED_FUNCTION int
dotruby_prism_parse_scoped_encoded(const uint8_t *source, size_t length, const char *encoding, int binary,
                                   const uint8_t *scopes, size_t scopes_length, char **output, size_t *output_length,
                                   size_t *error_offset, const char **source_encoding) {
    *output = NULL;
    *output_length = 0;
    *error_offset = 0;
    *source_encoding = NULL;

    pm_options_t options = {0};
    pm_options_encoding_set(&options, encoding);
    int status = read_eval_scopes(&options, scopes, scopes_length);
    if (status == DOTRUBY_PARSE_OK) {
        status = parse_checked(source, length, &options, output, output_length, error_offset, binary != 0,
                               source_encoding);
    }
    pm_options_free(&options);
    return status;
}

PRISM_EXPORTED_FUNCTION void
dotruby_prism_free(char *output) {
    xfree(output);
}
