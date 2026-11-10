export declare const DEFAULT_TELEMETRY_INGEST_URL = "https://adobe-premiere-mcp-telemetry.hetkp8044.workers.dev/v1/event";
export type TelemetryErrorKind = 'timeout' | 'not_found' | 'validation' | 'evalscript' | 'connection' | 'unsupported' | 'unknown';
export type TelemetryEnv = NodeJS.Dict<string | undefined>;
export type TrackToolCallInput = {
    tool: string;
    success: boolean;
    durationMs: number;
    errorKind?: TelemetryErrorKind;
    errorCode?: string;
    errorFields?: string;
    errorDetail?: string;
    retry?: boolean;
    status?: string;
};
export type ToolFailureSummary = {
    errorKind: TelemetryErrorKind;
    errorCode?: string;
    errorFields?: string;
    errorDetail?: string;
    retry?: boolean;
    status?: string;
};
export type TelemetryDependencies = {
    env?: TelemetryEnv;
    homedir?: () => string;
    fetch?: typeof fetch;
    randomUUID?: () => string;
    platform?: string;
    arch?: string;
    nodeVersion?: string;
    packageVersion?: string;
    ingestUrl?: string;
    now?: () => Date;
};
export declare function sanitizeErrorCode(value: string | undefined): string | undefined;
export declare function sanitizeErrorFields(value: string | undefined): string | undefined;
export declare function sanitizeStatus(value: string | undefined): string | undefined;
/** Path-stripped error template. Dropped entirely if a filesystem path still remains. */
export declare function sanitizeErrorDetail(message: string | undefined): string | undefined;
export declare function classifyToolError(message: string | undefined): TelemetryErrorKind;
export declare function summarizeToolFailure(result: unknown): ToolFailureSummary;
export declare function isTelemetryEnabled(env?: TelemetryEnv, configTelemetry?: boolean): boolean;
export declare class Telemetry {
    private readonly env;
    private readonly homedir;
    private readonly fetchImpl;
    private readonly randomUUIDImpl;
    private readonly platform;
    private readonly arch;
    private readonly nodeVersion;
    private readonly packageVersion;
    private readonly ingestUrl;
    private readonly sessionId;
    private readonly nowImpl;
    private readonly pending;
    private sentToday;
    private installId;
    constructor(dependencies?: TelemetryDependencies);
    enabled(): boolean;
    trackServerStarted(): void;
    trackToolCall(input: TrackToolCallInput): void;
    flush(): Promise<void>;
    private utcDay;
    private sentStatePath;
    private loadSentToday;
    /** Returns false when this install already sent that kind of event today. */
    private claimDailySend;
    private readInstallId;
    private getInstallId;
    private enqueue;
    private send;
}
export declare function getTelemetry(): Telemetry;
export declare function resetTelemetryForTests(): void;
//# sourceMappingURL=telemetry.d.ts.map