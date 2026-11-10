export declare const NPM_LATEST_URL = "https://registry.npmjs.org/adobe-premiere-pro-mcp/latest";
export declare const INSTALL_COMMAND = "npm install -g adobe-premiere-pro-mcp@latest && premiere-pro-mcp --install-cep";
export declare const UPDATE_SNOOZE_MS: number;
export declare const UPDATE_CACHE_TTL_MS: number;
export type UpdateEnv = NodeJS.Dict<string | undefined>;
export type UpdateStatus = {
    current: string;
    available: boolean;
    snoozed: boolean;
    latest?: string;
    skipped?: string;
    nextStep?: string;
    installCommand?: string;
};
export type UpdateCheckDeps = {
    env?: UpdateEnv;
    now?: () => number;
    homedir?: () => string;
    currentVersion?: string;
    fetchFn?: typeof fetch;
};
export declare function compareSemver(a: string, b: string): number;
export declare function isUpdateCheckEnabled(env?: UpdateEnv, configEnabled?: boolean): boolean;
export declare function checkForUpdate(deps?: UpdateCheckDeps): Promise<UpdateStatus>;
export declare function snoozeUpdate(deps?: Pick<UpdateCheckDeps, 'now' | 'homedir'>): void;
//# sourceMappingURL=update-check.d.ts.map