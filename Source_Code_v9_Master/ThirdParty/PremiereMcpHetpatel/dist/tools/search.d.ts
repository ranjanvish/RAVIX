/**
 * Anthropic-style tool search for the Premiere catalog.
 *
 * Hosts that dump every MCP schema into the model (Cursor, Codex without
 * native tool search) cannot afford 280 Premiere definitions. Claude Code
 * already defers MCP schemas and searches names; this module is the same
 * idea implemented as MCP tools so every client can do it:
 *
 *   1. Advertise a small always-on set (search + invoke + a few core tools).
 *   2. Search the rest with BM25 (natural language) or regex (name fragments).
 *   3. Inspect one schema, then call invoke_tool.
 *
 * Mirrors https://platform.claude.com/docs/en/agents-and-tools/tool-use/tool-search-tool
 * and the MCP client progressive-discovery layers (search → inspect → execute).
 */
export declare const SEARCH_QUERY_MAX_CHARS = 500;
export declare const SEARCH_PATTERN_MAX_CHARS = 200;
export declare const SEARCH_DEFAULT_LIMIT = 5;
export declare const SEARCH_MAX_LIMIT = 25;
export declare const CORE_ADVERTISED_TOOL_NAMES: readonly ["search_tools", "get_tool_schema", "invoke_tool", "verify_premiere_connection", "list_sequences"];
export type ToolsetMode = 'search' | 'full';
export type SearchDetail = 'names' | 'descriptions' | 'schema';
export type ToolCategory = 'connection' | 'discovery' | 'project' | 'media' | 'sequence' | 'timeline' | 'effects' | 'audio' | 'markers' | 'graphics' | 'export' | 'metadata' | 'source' | 'playback' | 'scripting' | 'other';
export type SearchableTool = {
    name: string;
    description: string;
    schemaText?: string;
    inputSchema?: unknown;
};
export type SearchToolsOptions = {
    query?: string;
    pattern?: string;
    limit?: number;
    detail?: SearchDetail;
    advertised?: readonly string[];
    toolset?: ToolsetMode;
};
export type ToolSearchMatch = {
    name: string;
    description: string;
    category: ToolCategory;
    score: number;
    inputSchema?: unknown;
};
export type ToolSearchResult = {
    success: true;
    mode: 'bm25' | 'regex' | 'categories';
    catalogSize: number;
    advertised: string[];
    toolset: ToolsetMode;
    limit: number;
    detail: SearchDetail;
    nextStep: string;
    matches: ToolSearchMatch[];
    categories?: Array<{
        category: ToolCategory;
        count: number;
        examples: string[];
    }>;
} | {
    success: false;
    status: 'validation';
    retry: false;
    errorCode: string;
    error: string;
};
export declare function resolveToolset(env?: NodeJS.Dict<string | undefined>): ToolsetMode;
export declare function categorizeTool(name: string): ToolCategory;
export declare function advertisedToolNames(env?: NodeJS.Dict<string | undefined>): readonly string[] | null;
export declare function searchPremiereTools(tools: SearchableTool[], options?: SearchToolsOptions): ToolSearchResult;
export declare function schemaTextFromShape(schema: {
    shape?: Record<string, {
        description?: string;
    }>;
} | undefined): string;
//# sourceMappingURL=search.d.ts.map