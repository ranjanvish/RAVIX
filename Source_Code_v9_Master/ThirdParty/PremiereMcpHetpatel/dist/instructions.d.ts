/**
 * Text MCP clients attach at initialize-time (`Server` `instructions`) and
 * via `premiere://config/get_instructions`. Keep this short: hosts that
 * inject it do so on every session, and this is the one place that can
 * stop an agent from spraying editing tools at a closed Premiere.
 */
export declare const MCP_SERVER_INSTRUCTIONS: string;
//# sourceMappingURL=instructions.d.ts.map