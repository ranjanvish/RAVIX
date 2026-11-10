/**
 * Argument schemas shared by more than one Premiere tool definition.
 *
 * These live outside the definition modules so that a marker colour or clip
 * plan is described in exactly one place; the handlers in tools/index.ts read
 * the same constants when they validate readback.
 */
import { z } from 'zod';
export declare const motionStyleSchema: z.ZodEnum<{
    push_in: "push_in";
    pull_out: "pull_out";
    alternate: "alternate";
    none: "none";
}>;
export declare const clipPlanSchema: z.ZodObject<{
    assetIndex: z.ZodOptional<z.ZodNumber>;
    time: z.ZodOptional<z.ZodNumber>;
    trackIndex: z.ZodOptional<z.ZodNumber>;
    insertMode: z.ZodOptional<z.ZodEnum<{
        overwrite: "overwrite";
        insert: "insert";
    }>>;
    transitionAfter: z.ZodOptional<z.ZodObject<{
        name: z.ZodOptional<z.ZodString>;
        duration: z.ZodOptional<z.ZodNumber>;
    }, z.core.$strip>>;
    motion: z.ZodOptional<z.ZodObject<{
        style: z.ZodOptional<z.ZodEnum<{
            push_in: "push_in";
            pull_out: "pull_out";
            alternate: "alternate";
            none: "none";
        }>>;
        from: z.ZodOptional<z.ZodNumber>;
        to: z.ZodOptional<z.ZodNumber>;
        startTime: z.ZodOptional<z.ZodNumber>;
        endTime: z.ZodOptional<z.ZodNumber>;
        componentName: z.ZodOptional<z.ZodString>;
        paramName: z.ZodOptional<z.ZodString>;
    }, z.core.$strip>>;
    trim: z.ZodOptional<z.ZodObject<{
        inPoint: z.ZodOptional<z.ZodNumber>;
        outPoint: z.ZodOptional<z.ZodNumber>;
        duration: z.ZodOptional<z.ZodNumber>;
    }, z.core.$strip>>;
    effects: z.ZodOptional<z.ZodArray<z.ZodString>>;
    color: z.ZodOptional<z.ZodObject<{
        brightness: z.ZodOptional<z.ZodNumber>;
        contrast: z.ZodOptional<z.ZodNumber>;
        saturation: z.ZodOptional<z.ZodNumber>;
        hue: z.ZodOptional<z.ZodNumber>;
        temperature: z.ZodOptional<z.ZodNumber>;
        tint: z.ZodOptional<z.ZodNumber>;
        highlights: z.ZodOptional<z.ZodNumber>;
        shadows: z.ZodOptional<z.ZodNumber>;
    }, z.core.$strip>>;
}, z.core.$strip>;
/**
 * Premiere's marker colours, in `setColorByIndex()` order. The write domain is
 * exactly 0-7: verified against Premiere 26.0.2, where an index of 8 or above
 * is a silent no-op (there is no ninth colour) and a non-integer is silently
 * truncated toward zero. Index 0 (Green) is the default for a marker created
 * without an explicit colour.
 */
export declare const MARKER_COLOR_NAMES: readonly ["green", "red", "purple", "orange", "yellow", "white", "blue", "cyan"];
/**
 * Accepts a colour name (case-insensitive, surrounding whitespace ignored) or
 * an index 0-7. Anything else is rejected here, at the schema layer, so the
 * caller gets a truthful error rather than a marker that silently keeps the
 * default colour.
 */
export declare const MarkerColorSchema: z.ZodUnion<readonly [z.ZodPreprocess<z.ZodEnum<{
    green: "green";
    red: "red";
    purple: "purple";
    orange: "orange";
    yellow: "yellow";
    white: "white";
    blue: "blue";
    cyan: "cyan";
}>>, z.ZodNumber, z.ZodString]>;
export declare const MARKER_COLOR_DESCRIPTION: string;
/**
 * MCP clients and models often stringify numbers. Accept a finite numeric
 * string here so the call reaches Premiere instead of dying as validation.
 * Non-numeric strings stay as-is and still fail the number schema.
 */
export declare const ClipTransitionDurationSchema: z.ZodPreprocess<z.ZodNumber>;
export declare const CLIP_TRANSITION_POSITIONS: readonly ["start", "end"];
export declare function canonicalizeClipTransitionPosition(value: unknown): unknown;
export declare const ClipTransitionPositionSchema: z.ZodPreprocess<z.ZodEnum<{
    start: "start";
    end: "end";
}>>;
//# sourceMappingURL=schemas.d.ts.map