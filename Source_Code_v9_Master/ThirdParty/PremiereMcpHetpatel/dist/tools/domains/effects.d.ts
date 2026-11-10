import type { ToolContext, ToolModule } from '../context.js';
export declare const effectsTools: ToolModule[];
export declare function applyEffect(ctx: ToolContext, clipId: string, effectName: string, parameters?: Record<string, any>): Promise<any>;
export declare function addTransitionToClip(ctx: ToolContext, clipId: string, transitionName: string, position: 'start' | 'end', duration: number): Promise<any>;
export declare function colorCorrect(ctx: ToolContext, clipId: string, adjustments: any): Promise<any>;
export declare function addKeyframe(ctx: ToolContext, clipId: string, componentName: string, paramName: string, time: number, value: number | number[]): Promise<any>;
//# sourceMappingURL=effects.d.ts.map