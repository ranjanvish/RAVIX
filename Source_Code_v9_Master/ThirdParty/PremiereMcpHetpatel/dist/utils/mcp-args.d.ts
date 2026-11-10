/**
 * Agents and MCP clients often send snake_case keys and stringify numbers.
 * Canonicalize those before Zod so the call reaches Premiere instead of dying
 * as a ~12ms validation error.
 *
 * ID-like strings that happen to be numeric are left alone — clip and sequence
 * GUIDs must stay strings.
 */
export declare function canonicalizeMcpArgs(args: Record<string, unknown>): Record<string, unknown>;
//# sourceMappingURL=mcp-args.d.ts.map