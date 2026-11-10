export declare function isBridgeUnavailableMessage(message: string): boolean;
export declare function bridgeUnavailableResult(tool: string, message: string): {
    success: false;
    error: string;
    tool: string;
    retry: false;
    status: 'bridge_unavailable';
    userActionRequired: true;
    agentAction: 'verify_premiere_connection';
    nextStep: string;
};
//# sourceMappingURL=errors.d.ts.map