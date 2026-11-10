/**
 * Security utilities for input validation and sanitization
 *
 * This module deliberately holds only what is wired up. It previously also
 * exported sanitizeInput, validateProjectName, validateNumber, validateArray,
 * validateColor, a RateLimiter and an AuditLogger. None of them were imported by
 * any tool path, and none were covered by a test.
 *
 * sanitizeInput was the actively harmful one. It stripped control characters and
 * backslash-escaped quotes, so a bin legitimately named 12" would have been
 * stored as 12\", and a clip name containing a control character would have been
 * silently altered rather than rejected. Worse, its presence beside a proven
 * ExtendScript injection hole invited the assumption that arguments were being
 * sanitized somewhere. They were not: nothing ever called it.
 *
 * Injection is prevented instead by serialising every interpolated value through
 * JSON.stringify at the point of use, which is correct for arbitrary input
 * rather than lossy, and control characters are handled in the bridge prelude
 * where the response is built.
 */
/**
 * Validates file paths to prevent path traversal attacks
 */
export declare function validateFilePath(filePath: string, allowedDirs?: string[]): {
    valid: boolean;
    normalized?: string;
    error?: string;
};
/**
 * Creates a safe temp directory with proper permissions
 */
export declare function createSecureTempDir(sessionId: string): string;
//# sourceMappingURL=security.d.ts.map