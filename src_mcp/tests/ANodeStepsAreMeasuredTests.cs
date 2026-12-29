using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s1 t2 (M4, M5, M6, M9, M10): the Node commands of a detected project, run INSIDE the check unit of E2 exactly as a coder job's steps are — the product's own <see cref="CheckBoundary"/> and <see cref="BoundaryJob"/>, no property changed, the project folder as the
/// working folder — on scratch projects (jest, vitest, node:test, typescript, a project whose lock file is out of step). The numbers and the consoles are in <c>v2/epoch-3/e4-adapters-coder-hardening/RESULTS_s1_node.md</c> and <c>src_mcp/tests/fixtures/toolchain</c>.
/// </summary>
/// <remarks>
/// Skipped unless <c>COAI_RECORD_NODE</c> names an ABSENT folder on a real disk with a short path. It needs the network (the registry) and about 10 minutes. The home of the unit is the stand-in of <see cref="MeasureBed"/> with a COPY of node; the real home is not used. No model is started.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ANodeStepsAreMeasuredTests
{
    private const string RecordVariable = "COAI_RECORD_NODE";

    private const string TwoFailures = """
        import { test, expect } from 'vitest';

        test('passes always', () => { expect(1 + 1).toBe(2); });
        test('fails on the value', () => { expect(1 + 1).toBe(3); });
        test('fails by throwing', () => { throw new Error('boom from the scratch test'); });
        """;

    private static string Package(string name, string test, string dev, string type = "module") =>
        $$"""
        {
          "name": "{{name}}",
          "version": "1.0.0",
          "private": true,
          "type": "{{type}}",
          "scripts": {
            "test": "{{test}}",
            "build": "tsc -p .",
            "typecheck": "tsc --noEmit"
          }{{(dev.Length == 0 ? string.Empty : $",\n  \"devDependencies\": {{ {dev} }}")}}
        }
        """;

    private const string TsConfig = """{ "compilerOptions": { "strict": true, "target": "es2022", "module": "nodenext", "rootDir": "src", "outDir": "dist" }, "include": ["src"] }""";

    private static IReadOnlyDictionary<string, string> Scratch() => new Dictionary<string, string>
    {
        ["jest/.gitignore"] = "node_modules/\ndist/\n",
        ["jest/package.json"] = Package("scratch-jest", "jest", "\"jest\": \"*\"", "commonjs"),
        ["jest/sum.test.js"] = "test('passes always', () => { expect(1 + 1).toBe(2); });\ntest('fails on the value', () => { expect(1 + 1).toBe(3); });\ntest('fails by throwing', () => { throw new Error('boom from the scratch test'); });\n",
        ["jest/empty.test.js"] = "// a test file with no test in it\n",
        ["jest/helper.js"] = "module.exports = 1;\n",
        ["vitest/.gitignore"] = "node_modules/\ndist/\n",
        ["vitest/package.json"] = Package("scratch-vitest", "vitest run", "\"vitest\": \"*\""),
        ["vitest/sum.test.js"] = TwoFailures,
        ["vitest/empty.test.js"] = "// a test file with no test in it\n",
        ["vitest/helper.js"] = "export default 1;\n",
        ["nodetest/.gitignore"] = "node_modules/\ndist/\n",
        ["nodetest/package.json"] = Package("scratch-nodetest", "node --test", string.Empty),
        ["nodetest/sum.test.js"] = "import test from 'node:test';\nimport assert from 'node:assert/strict';\ntest('passes always', () => { assert.equal(1 + 1, 2); });\ntest('fails on the value', () => { assert.equal(1 + 1, 3); });\ntest('fails by throwing', () => { throw new Error('boom from the scratch test'); });\n",
        ["nodetest/empty.test.js"] = "// a test file with no test in it\n",
        ["nodetest/helper.js"] = "export default 1;\n",
        ["tserrors/.gitignore"] = "node_modules/\ndist/\n",
        ["tserrors/package.json"] = Package("scratch-tserrors", "echo no tests", "\"typescript\": \"*\""),
        ["tserrors/tsconfig.json"] = TsConfig,
        ["tserrors/src/index.ts"] = "const count: number = 'not a number';\nfunction shout(text: string): string { return text.toUpperCase(); }\nshout(42);\nexport { count };\n",
        ["tsok/.gitignore"] = "node_modules/\ndist/\n",
        ["tsok/package.json"] = Package("scratch-tsok", "echo no tests", "\"typescript\": \"*\""),
        ["tsok/tsconfig.json"] = TsConfig,
        ["tsok/src/index.ts"] = "export function add(a: number, b: number): number { return a + b; }\n",
        ["badci/.gitignore"] = "node_modules/\ndist/\n",
        ["uncached/.gitignore"] = "node_modules/\ndist/\n",
        ["uncached/package.json"] = Package("scratch-uncached", "echo no tests", "\"left-pad\": \"1.3.0\""),
        ["badci/package.json"] = Package("scratch-badci", "echo no tests", "\"is-odd\": \"3.0.1\""),
        ["badci/package-lock.json"] = """{ "name": "scratch-badci", "version": "1.0.0", "lockfileVersion": 3, "requires": true, "packages": { "": { "name": "scratch-badci", "version": "1.0.0" } } }""",
        ["noignore/package.json"] = Package("scratch-noignore", "echo no tests", "\"is-odd\": \"3.0.1\""),
    };

    private static string Root => Environment.GetEnvironmentVariable(RecordVariable) ?? string.Empty;

    private static async Task<string> Listing(MeasureBed bed, string folder)
    {
        var done = await bed.Launcher.RunAsync(new CoaiMcp.Runners.Processes.ProcessRequest("ls", ["-A", folder], bed.Folder));

        return done.StdOut.Replace('\n', ' ').Trim();
    }
}
