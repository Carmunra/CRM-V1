import { spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { randomUUID } from 'node:crypto';

// Execute one synchronous or Task-returning xUnit fact when VSTest's testhost
// transport is unavailable. Keep test discovery and fixtures on dotnet test.
function dotnet(args, capture = false) {
  const run = spawnSync('dotnet', args, {
    stdio: capture ? ['ignore', 'pipe', 'inherit'] : 'inherit',
    encoding: 'utf8'
  });
  if (run.error) throw run.error;
  return capture && run.status === 0 ? run.stdout.trim() : run.status ?? 1;
}

function runFact(className, methodName) {
  if (!className || !methodName) throw new Error('Specify the test class and method names.');
  const build = dotnet(['build', 'Renaissance.Crm.sln', '--no-restore', '-m:1']);
  if (build !== 0) return build;

  const sdkVersion = dotnet(['--version'], true);
  const sdks = dotnet(['--list-sdks'], true);
  const sdk = typeof sdks === 'string' && sdks.split(/\r?\n/)
    .find(line => line.startsWith(sdkVersion + ' '))?.match(/\[(.+)\]$/)?.[1];
  if (!sdk) throw new Error('Could not locate the active .NET SDK.');
  const packs = join(sdk, '..', 'packs', 'Microsoft.NETCore.App.Ref');
  const version = readdirSync(packs).filter(name => name.startsWith('10.0.'))
    .sort((a, b) => b.localeCompare(a, undefined, { numeric: true }))[0];
  if (!version) throw new Error('Could not locate the .NET 10 reference pack.');

  const output = resolve('src/Renaissance.Api.Tests/bin/Debug/net10.0');
  const scratch = mkdtempSync(join(tmpdir(), 'renaissance-fact-'));
  const source = join(scratch, 'Program.cs');
  const executable = join(output, 'Fact-' + randomUUID() + '.dll');
  try {
    writeFileSync(source, `using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

var assembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Renaissance.Api.Tests.dll"));
var type = assembly.GetType(args[0], throwOnError: true)!;
var method = type.GetMethod(args[1]) ?? throw new InvalidOperationException("Test method not found.");
try
{
    if (method.Invoke(Activator.CreateInstance(type), null) is Task pending)
        await pending;
    Console.WriteLine($"Passed: {method.Name}");
    return 0;
}
catch (Exception error)
{
    Console.WriteLine(error is TargetInvocationException ? error.InnerException : error);
    Console.WriteLine($"Failed: {method.Name}");
    return 1;
}
`);
    const refs = join(packs, version, 'ref', 'net10.0');
    const compile = dotnet([
      join(sdk, sdkVersion, 'Roslyn', 'bincore', 'csc.dll'), '-nologo', '-target:exe',
      '-out:' + executable,
      ...readdirSync(refs).filter(name => name.endsWith('.dll')).map(name => '-r:' + join(refs, name)),
      source
    ]);
    if (compile !== 0) return compile;
    return dotnet([
      'exec', '--runtimeconfig', join(output, 'Renaissance.Api.Tests.runtimeconfig.json'),
      '--depsfile', join(output, 'Renaissance.Api.Tests.deps.json'), executable, className, methodName
    ]);
  } finally {
    rmSync(executable, { force: true });
    rmSync(scratch, { recursive: true, force: true });
  }
}

process.exitCode = runFact(process.argv[2], process.argv[3]);
