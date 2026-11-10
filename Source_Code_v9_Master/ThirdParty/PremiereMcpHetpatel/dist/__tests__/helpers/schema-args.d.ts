/**
 * Building arguments for every tool, from its schema.
 *
 * Shared by the injection and undefined-identifier guards. Both used to drive
 * tools from a hand-maintained argument map, which decided what they could see:
 * a key missing from the map meant the branch guarded by that key was never
 * emitted, so a defect inside it was invisible while the suite stayed green.
 *
 * Nothing here dispatches on `_def.typeName`. It is `undefined` in this zod
 * build, and a guard that relied on it silently degraded to a default for every
 * field — reaching a third of the tools a working dispatch reaches.
 */
/**
 * Zod exposes these publicly. Reaching into `_def` is what produced the bugs this
 * helper exists to avoid: `_def.typeName` is undefined here, `_def.values` is
 * undefined for enums (members live on `.options`), and `_def.type` is the string
 * "array" rather than the element schema. Each wrong guess degraded silently to a
 * default that the schema then rejected, dropping the tool from every sweep.
 */
export type Schema = {
    constructor?: {
        name?: string;
    };
    shape?: Record<string, Schema>;
    element?: Schema;
    options?: Schema[] | string[];
    unwrap?: () => Schema;
    safeParse?: (value: unknown) => {
        success: boolean;
    };
};
export type ToolLike = {
    name: string;
    inputSchema?: {
        shape?: Record<string, Schema>;
    };
};
/** Does this schema accept the value? The only question that actually matters. */
export declare const accepts: (schema: Schema, value: unknown) => boolean;
/**
 * A value the schema accepts.
 *
 * The structural guess is checked rather than trusted: if an accessor is wrong for
 * this zod build, the guess is rejected and candidates are tried instead, so a
 * mis-read schema costs a slower path rather than a silently dropped tool.
 */
export declare function seed(schema: Schema, key?: string): unknown;
/**
 * Every declared parameter populated, optionals included.
 *
 * Optionals matter most: a tool that emits `${comment ? ... : ''}` only reveals
 * that branch when `comment` is supplied.
 */
export declare function seedArgs(tool: ToolLike): Record<string, unknown>;
/** Only the parameters a tool actually requires, so omitted-branch code is emitted too. */
export declare function seedRequiredArgs(tool: ToolLike): Record<string, unknown>;
/** Every path in a seeded value that holds a string, as a list of keys/indices. */
export declare function stringPaths(value: unknown, prefix?: (string | number)[]): (string | number)[][];
/** A copy of `base` with `payload` substituted at `path`. */
export declare function withPayloadAt(base: unknown, path: (string | number)[], payload: string): unknown;
/**
 * The argument names a tool actually reads, taken from the script it emits.
 *
 * The 168 "expanded" tools declare `z.record(z.string(), z.any())` — a free-form
 * bag with no `.shape` — so seeding from the schema yields `{}` and they carry no
 * fuzzable position at all. That silently excluded 60% of the catalogue from the
 * injection sweep while every floor and every acceptance check still passed,
 * because an empty object is a perfectly valid record.
 *
 * Their generated script names what it reads (`args.sequenceId`, `args.name`), so
 * the names come from there. Derived rather than hand-listed, so a tool that
 * starts reading a new argument is covered without anyone remembering to add it.
 */
export declare function argNamesFromScript(script: string, tool: string, includeHelpers?: boolean): string[];
/**
 * Arguments for a tool whose schema declares no fields.
 *
 * Values are chosen the same way as elsewhere: a name that looks numeric or
 * boolean gets that, everything else a string, so the tool is not rejected before
 * it emits.
 */
export declare function seedFreeFormArgs(names: string[]): Record<string, unknown>;
//# sourceMappingURL=schema-args.d.ts.map