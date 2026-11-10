/**
 * Loading the CEP panel so its own code can be driven.
 *
 * Tests here kept re-deriving what the panel does by reading its source — the
 * line that builds `fullScript`, the reject-pattern array, the length ceiling —
 * and every one of those was defeated by an ordinary edit that left the panel
 * behaving differently while the assertion still matched:
 *
 *   - pinning the `fullScript` assignment missed `evalScript(script)`, so the
 *     prelude stopped being prepended with the suite green
 *   - the length ceiling was read with a first-match regex, so a doc comment
 *     restating the old value hid a real ceiling low enough to reject every call
 *   - the pattern list was read up to the first `];`, so moving patterns into a
 *     second array silently shortened it
 *
 * Driving the panel removes the whole class: whatever it actually does is what
 * gets asserted. `jest.config.js` sets `roots: ['<rootDir>/src']`, so nothing
 * under `cep-plugin/` is collected as a test — this is how that code is reached.
 */
export declare const PANEL_PATH: string;
export interface LoadedPanel {
    /** A bridge instance with its prototype methods, no constructor side effects. */
    bridge: Record<string, any>;
    /** Whatever the panel last handed to evalScript. */
    handedToEvalScript: () => string;
    /** The fs stub the panel closed over at load. */
    fs: {
        writeFileSync: jest.Mock;
        existsSync: jest.Mock;
    };
}
export declare function loadPanel(): LoadedPanel;
//# sourceMappingURL=panel.d.ts.map