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
import vm from 'vm';
import path from 'path';
const realFs = jest.requireActual('fs');
export const PANEL_PATH = path.join(__dirname, '..', '..', '..', 'cep-plugin', 'bridge-cep.js');
/** Minimal stand-ins for what the panel pulls in at load time. */
function nodeStub(name, fsStub) {
    if (name === 'fs')
        return fsStub;
    if (name === 'path') {
        return {
            join: (...parts) => parts.join('/'),
            basename: (value) => value.replace(/^.*[/\\]/, ''),
            dirname: (value) => {
                const normalized = String(value).replace(/\\/g, '/');
                const index = normalized.lastIndexOf('/');
                return index <= 0 ? normalized : normalized.slice(0, index);
            },
            delimiter: ':',
        };
    }
    if (name === 'os') {
        return {
            tmpdir: () => '/tmp',
            homedir: () => '/tmp',
            platform: () => 'darwin',
            arch: () => 'arm64',
        };
    }
    return {};
}
export function loadPanel() {
    const source = realFs.readFileSync(PANEL_PATH, 'utf8');
    let handed = '';
    const fsStub = {
        existsSync: jest.fn(() => false), mkdirSync: () => { }, readdirSync: () => [],
        readFileSync: () => '', writeFileSync: jest.fn(), unlinkSync: () => { },
        renameSync: () => { }, statSync: () => ({ isDirectory: () => false }),
    };
    const sandbox = {
        window: {},
        document: { addEventListener() { }, getElementById: () => null, readyState: 'complete' },
        navigator: { userAgent: 'test' },
        setTimeout: (fn, ms) => setTimeout(fn, ms),
        clearTimeout: (id) => clearTimeout(id),
        setInterval: () => 0,
        clearInterval: () => { },
        console: { log() { }, warn() { }, error() { } },
        require: (name) => nodeStub(name, fsStub),
        __dirname: '/fake-cep',
        CSInterface: function () {
            return {
                getHostEnvironment: () => ({ appName: 'PPRO', appVersion: '26.0.0' }),
                evalScript: (script) => { handed = script; },
                addEventListener() { },
            };
        },
    };
    vm.createContext(sandbox);
    vm.runInContext(source, sandbox);
    const Bridge = sandbox.window.MCPPremiereBridge;
    if (typeof Bridge !== 'function')
        throw new Error('panel did not export MCPPremiereBridge');
    // Prototype only: running the constructor would start timers and touch disk.
    const bridge = Object.create(Bridge.prototype);
    bridge.csInterface = new sandbox.CSInterface();
    bridge.normalizeHostEnvironment = (value) => value;
    bridge.log = () => { };
    return { bridge, handedToEvalScript: () => handed, fs: fsStub };
}
//# sourceMappingURL=panel.js.map