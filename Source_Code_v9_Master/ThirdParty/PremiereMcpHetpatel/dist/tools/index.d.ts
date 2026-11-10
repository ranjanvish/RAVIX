import type { PremiereProTransport } from '../bridge/types.js';
import type { MCPTool } from './types.js';
export type { MCPTool } from './types.js';
export { evaluateTextInjectionResult } from './domains/graphics.js';
export declare function findNulByteArgument(value: any, path?: string): string | null;
export declare class PremiereProTools {
    private logger;
    private context;
    constructor(bridge: PremiereProTransport);
    private getLocalTools;
    getAvailableTools(): MCPTool[];
    getAdvertisedTools(): MCPTool[];
    executeTool(name: string, args: Record<string, any>): Promise<any>;
    private searchToolsCatalog;
    private getToolSchema;
    private invokeCatalogTool;
}
//# sourceMappingURL=index.d.ts.map