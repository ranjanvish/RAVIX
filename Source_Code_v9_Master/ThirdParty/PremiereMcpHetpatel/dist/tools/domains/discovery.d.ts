import type { ToolContext, ToolModule } from '../context.js';
export declare const discoveryTools: ToolModule[];
export interface EncoderPresetEntry {
    name: string;
    path: string;
    source: 'user';
    ameVersion: string;
}
interface EncoderPresetDiscovery {
    success: true;
    presets: EncoderPresetEntry[];
    count: number;
    searchedDirectories: string[];
    errors: Array<{
        path: string;
        error: string;
    }>;
    factoryPresets: {
        supported: false;
        note: string;
    };
}
export declare function listSequenceTracks(ctx: ToolContext, sequenceId: string): Promise<any>;
export declare function getEncoderPresets(directories?: string[]): Promise<EncoderPresetDiscovery>;
export {};
//# sourceMappingURL=discovery.d.ts.map