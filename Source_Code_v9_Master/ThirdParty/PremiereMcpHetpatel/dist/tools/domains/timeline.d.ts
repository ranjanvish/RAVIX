import type { ToolContext, ToolModule } from '../context.js';
export declare const timelineTools: ToolModule[];
export declare function addToTimeline(ctx: ToolContext, sequenceId: string, projectItemId: string, trackIndex: number, time: number, insertMode?: string, linkAudio?: boolean, sourceInPoint?: number, sourceOutPoint?: number): Promise<any>;
export declare function trimClip(ctx: ToolContext, clipId: string, inPoint?: number, outPoint?: number, duration?: number): Promise<any>;
//# sourceMappingURL=timeline.d.ts.map