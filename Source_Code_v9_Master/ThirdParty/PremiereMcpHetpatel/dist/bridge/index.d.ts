/**
 * Bridge module for communicating with Adobe Premiere Pro
 *
 * This module handles the communication between the MCP server and Adobe Premiere Pro
 * using various methods including UXP, ExtendScript, and file-based communication.
 */
import type { EnsureHostOptions, EnsureHostResult, PremiereProTransport } from './types.js';
export declare const BRIDGE_HEARTBEAT_FILE = "bridge-heartbeat.json";
export declare const BRIDGE_PANEL_ABSENT_MS = 1500;
export declare const BRIDGE_HEARTBEAT_STALE_MS = 2500;
export declare const HEALTH_CHECK_TIMEOUT_MS = 8000;
export declare const BRIDGE_PANEL_NOT_RUNNING = "MCP Bridge is not running. Open Adobe Premiere Pro. The MCP Bridge panel auto-starts when Premiere opens it. If the panel is missing, choose Window > Extensions > MCP Bridge. Call verify_premiere_connection once rather than retrying other tools.";
export declare const BRIDGE_NOT_STARTED = "MCP Bridge panel is open but the bridge is not started. Click Start Bridge, wait until it says Connected, then retry once.";
export declare const PREMIERE_LAUNCH_WAIT_MS = 45000;
/**
 * Join Premiere install/launch paths using `process.platform`, not the OS
 * Node's default `path.join` was compiled for. Tests stub `process.platform`
 * to `darwin`/`win32`; on Windows CI the default joiner still uses
 * backslashes, which turned `open -a /Applications/...` into
 * `open -a \\Applications\\...`.
 */
export declare function joinPremiereHostPath(...segments: string[]): string;
/** Function names the prelude actually defines. Tests must derive the host-global allowlist from this, not a parallel handwritten list. */
export declare function listPreludeHelperNames(source?: string): string[];
export interface PremiereProProject {
    id: string;
    name: string;
    path: string;
    isOpen: boolean;
    sequences: PremiereProSequence[];
    projectItems: PremiereProProjectItem[];
}
export interface PremiereProSequence {
    id: string;
    name: string;
    duration: number;
    frameRate: number;
    videoTracks: PremiereProTrack[];
    audioTracks: PremiereProTrack[];
}
export interface PremiereProTrack {
    id: string;
    name: string;
    type: 'video' | 'audio';
    clips: PremiereProClip[];
}
export interface PremiereProClip {
    id: string;
    name: string;
    inPoint: number;
    outPoint: number;
    duration: number;
    mediaPath?: string;
}
export interface PremiereProProjectItem {
    id: string;
    name: string;
    type: 'footage' | 'sequence' | 'bin';
    mediaPath?: string;
    duration?: number;
    frameRate?: number;
}
export interface PremiereProEffect {
    id: string;
    name: string;
    category: string;
    parameters: Record<string, any>;
}
export declare class PremiereProBridge implements PremiereProTransport {
    private logger;
    private communicationMethod;
    private tempDir;
    private readonly usesExternalTempDir;
    private uxpProcess?;
    private isInitialized;
    private sessionId;
    private premiereInstallPath;
    private premiereLaunchPath;
    constructor();
    initialize(): Promise<void>;
    private setupTempDirectory;
    private detectPremiereProInstallation;
    private findPremiereLaunchPath;
    ensureHost(options?: EnsureHostOptions): Promise<EnsureHostResult>;
    private isPremiereProcessRunning;
    private launchPremiere;
    private waitForStartedHeartbeat;
    private initializeCommunication;
    private isSelfInvokingScript;
    /**
     * Repairs the two characters that survive JSON.stringify but not the trip
     * into Premiere. Both were reproduced against a live 26.0.2 host.
     *
     * U+2028 and U+2029 are legal unescaped inside a JSON string, so
     * JSON.stringify leaves them raw — but they are line terminators to a
     * JavaScript parser, so a marker named with one produced a generated script
     * with a string literal split across two lines, and the whole call died as
     * "ExtendScript execution failed via CEP evalScript()". Re-escaping them is
     * safe here because everything this server generates is otherwise ASCII, so
     * the only place either can appear is inside a string literal.
     */
    private static repairScriptLineTerminators;
    /**
     * A NUL truncates the script at that byte on the way through evalScript, so
     * the host silently receives a prefix of what was sent — a marker named
     * "p\0q" was created as "p". Truncated input is worse than a rejected call,
     * so refuse it and say which argument carried it.
     */
    private static assertNoNulByte;
    private buildExecutableScript;
    executeScript(script: string, timeoutMs?: number, callerAuthored?: boolean): Promise<any>;
    private readHeartbeat;
    private waitForResponse;
    private timeoutMessage;
    createProject(name: string, location: string): Promise<PremiereProProject>;
    openProject(path: string): Promise<PremiereProProject>;
    saveProject(): Promise<void>;
    importMedia(filePath: string, binName?: string): Promise<PremiereProProjectItem>;
    createSequence(name: string, presetPath: string): Promise<PremiereProSequence>;
    addToTimeline(sequenceId: string, projectItemId: string, trackIndex: number, time: number, linkAudio?: boolean, sourceInPoint?: number, sourceOutPoint?: number, insertMode?: string): Promise<PremiereProClip>;
    addToTimelineBatch(sequenceId: string, clips: Array<{
        projectItemId: string;
        trackIndex: number;
        time: number;
        linkAudio?: boolean;
        sourceInPoint?: number;
        sourceOutPoint?: number;
    }>): Promise<any>;
    renderSequence(sequenceId: string, outputPath: string, presetPath: string, options?: {
        sourceRange?: 'entire' | 'in_out' | 'work_area';
        removeOnCompletion?: boolean;
    }): Promise<any>;
    /**
     * Avoid calling app.encoder.launchEncoder() when AME is absent: Premiere shows
     * a blocking native warning in that case. An unreadable install directory is
     * treated as unknown, so a transient filesystem error does not disable export.
     */
    private findInstalledMediaEncoder;
    listProjectItems(): Promise<PremiereProProjectItem[]>;
    cleanup(): Promise<void>;
}
//# sourceMappingURL=index.d.ts.map