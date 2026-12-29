using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The PREVIOUS release, run: it has no route for a comment, and that is the whole mechanism.
/// </summary>
/// <remarks>
/// <para><b>Why the real old artefact and not a description of one.</b> Every other test of this
/// story is two halves of one checkout agreeing with each other. The promise that matters is about a
/// binary built weeks ago and running on somebody's host, and the only thing that can be asked about
/// that binary is the binary. A plan round put it plainly: a capability the client merely ASKS about
/// cannot make an old server refuse — the probe reaches one node and the POST reaches another during
/// a rollout, and by then the comment is gone and a retry is answered <c>duplicate</c>. So a comment
/// travels on a route the old binary does not have, and this asserts both halves of that: 404 on the
/// new route, and the old route accepting the same document with nowhere to put the field.</para>
/// <para><b>Pinned, not "the latest release".</b> The tag, the file name and the SHA-256 are
/// constants here, and the archive is verified against the hash before anything in it is executed.
/// A test that downloads whatever is newest would one day download a build that HAS the route and
/// pass by agreeing with itself; and running an unverified binary from the network inside a test
/// suite is not something this repository does.</para>
/// <para><b>It SKIPS locally and FAILS on CI.</b> The archive is linux-x64 and most work here
/// happens on Windows, so the honest local answer is a skip with a reason. On CI the workflow
/// downloads the archive and sets the variable, so an unset variable there means the download step
/// was removed or broke — which must be red, because a silent skip of this one test is a silent
/// removal of the only evidence the mechanism works.</para>
/// <para>A partial of <see cref="TheBuiltBinariesTests"/> rather than a class of its own, which is
/// where the plan first put it: the machinery for launching a real server on a real port, draining
/// its pipes and retrying a lost port is all here already, along with the throwaway data directory
/// and the collection attribute that stops process-launching tests running beside each other. A
/// second class would have copied that or exported it; the harness's own docblock says why it is
/// bound to this fixture.</para>
/// </remarks>
public sealed partial class TheBuiltBinariesTests
{
}
