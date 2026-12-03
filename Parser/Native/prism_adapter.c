#include "prism.h"

enum {
    DOTRUBY_PARSE_OK = 0,
    DOTRUBY_PARSE_SYNTAX_ERROR = 1,
    DOTRUBY_PARSE_OUT_OF_MEMORY = 2
};

// The output is the requested AST format on success and UTF-8 on syntax error.
// The caller owns the output and releases it with dotruby_prism_free.
static int
parse_checked(const uint8_t *source, size_t source_length,
                        char **output, size_t *output_length, size_t *error_offset, bool binary) {
    *output = NULL;
    *output_length = 0;
    *error_offset = 0;

    pm_buffer_t buffer;
    if (!pm_buffer_init(&buffer)) return DOTRUBY_PARSE_OUT_OF_MEMORY;

    pm_parser_t parser;
    pm_parser_init(&parser, source, source_length, NULL);
    pm_node_t *root = pm_parse(&parser);

    int status = DOTRUBY_PARSE_OK;
    const pm_diagnostic_t *error = (const pm_diagnostic_t *) parser.error_list.head;
    if (error != NULL) {
        status = DOTRUBY_PARSE_SYNTAX_ERROR;
        *error_offset = (size_t) (error->location.start - source);
        pm_buffer_append_string(&buffer, error->message, strlen(error->message));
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
    return parse_checked(source, length, output, output_length, error_offset, false);
}

PRISM_EXPORTED_FUNCTION int
dotruby_prism_parse_binary(const uint8_t *source, size_t length,
                          char **output, size_t *output_length, size_t *error_offset) {
    return parse_checked(source, length, output, output_length, error_offset, true);
}

PRISM_EXPORTED_FUNCTION void
dotruby_prism_free(char *output) {
    xfree(output);
}
