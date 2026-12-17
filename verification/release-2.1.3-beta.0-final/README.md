# Corrected XBoundObject 2.1.3-beta.0 release candidate

Verified December 17, 2026 on ASTRALIS. The developer explicitly retained
`2.1.3-beta.0` for this corrected local release candidate. The earlier local draft
was preserved byte-for-byte in `previous-draft/`; neither candidate was installed
into a package feed or published by Gabriel.

## Event contract

| Event | Sender | `ObjectBoundEventArgs.BoundObject` |
| --- | --- | --- |
| `ObjectBound` | Parent `XElement` | `XBoundAttribute`, retaining access to its `Tag` |
| `BoundObjectChanged` | `XBoundAttribute` | The newly accepted `Tag` |

The parameterless raisers use the attribute's own parent/identity. Binding helpers
raise `ObjectBound` after attachment. Constructor initialization may raise
`BoundObjectChanged` before attachment. Null and reentrant Tag writes are rejected;
accepted outer values survive rejection. Different attributes may notify within
one call chain, and a cycle back to an active attribute is rejected. Disposal
clears the per-attribute guard so later changes can notify.

Subscriber exceptions use Common's `RethrowSoft` boundary. The interrupted
multicast dispatch does not resume, but later changes remain possible. These
semantics, event nullability, and sender/payload roles are documented in source,
the packaged README, and package release notes.

## Verification

| Check | Result |
| --- | --- |
| Offline restore and installed dependency verification | Passed; 52 identities |
| Debug solution build | Passed, 0 errors; 172 warnings retained |
| Handwritten direct MSTest executable | 39 passed, 0 failed, 0 skipped |
| Nemesis direct MSTest executable | 20 passed, 0 failed, 0 skipped |
| Signed Release build and local package | Passed |
| Forced strong-name verification (`sn -vf`) | Passed |
| Nemesis against the packaged Release DLL | 20 passed, 0 failed, 0 skipped |
| NuGet metadata and archive contents | Passed |

The source result is **59 cases: 39 handwritten plus 20 Nemesis**. The Release run
repeats the same 20 Nemesis cases and does not increase the unique-case total.
The historical suite targets published `2.0.3`; it compiled but was not run or
counted as verification of this candidate. Windows verification does not establish
an Android or iOS build/runtime result; the library retains `netstandard2.0` and
its existing portable dependencies.

The four new guard cases verify handled/unhandled rejection, payload and reference
identity, per-attribute nesting, a two-attribute cycle, recovery after subscriber
failure, later notifications, and separation from binding notifications. Existing
binding-upgrade cases also pass with the restored `ObjectBound` payload.

The developer updated the handwritten callback to receive the XBA through sender
and added type checks. Gabriel did not edit that handwritten test or its expected
snapshots. A rebuild was initially blocked by a held test DLL; the developer
released the file and the fresh rebuild/run succeeded. The suite used its existing
STA clipboard helpers under narrowly scoped desktop access.

## Validation limits

Assertions thrown inside an event callback are themselves caught by the soft
dispatch boundary. A diagnostic-count assertion alone can therefore mistake an
assertion failure for the expected rejection diagnostic. The Nemesis checks
assert outside dispatch and independently verify exception identity/type, accepted
Tag identity, payloads, and later notifications.

The installed Common `1.1.2` reports `RethrowSoft` with `Handled=true` and an unnamed
mode value `0`. The guard tests verify the observed exception and handling state;
they do not invent an unavailable `ThrowOrAdvise.RethrowSoft` enum member or change
the Common package.

## Package

`IVSoftware.Portable.Xml.Linq.XBoundObject/bin/Release/IVSoftware.Portable.Xml.Linq.XBoundObject.2.1.3-beta.0.nupkg`

- Package SHA-256: `fdcd78653bb9a05ddfe583c664e57b68d85c1bdc0cfa7713e0975f1bcf119903`
- DLL SHA-256: `cef3dc0408b5a17c092ddd196902e6b845b365f34a81b4abd8541e6ef077e84b`
- Assembly: `2.1.3.0`, public key token `becf53b24b0b41eb`.
- The tested Release DLL matches the packaged DLL byte-for-byte.
- Authors, MIT license, README, icon, dependency versions, event release notes,
  and the sole `netstandard2.0` library asset were checked.
- No signing keys, tests, or source copies are packed. Assembly strong-name
  signing is distinct from a nuget.org repository signature; no publication occurred.

Dependencies remain Common `1.1.2`, Disposable `2.0.0`, Threading `2.0.0`, and
WatchdogTimer `2.0.0-rc`. All IVSoftware package dependencies were verified as
canonical nuget.org contents. Two established non-IVSoftware witnesses retain
the Microsoft SDK source: `Newtonsoft.Json/13.0.1` and
`System.Reflection.Metadata/1.6.0`. Source paths, hashes, signatures, and offline
revocation limitations are recorded in the package-verification evidence.

The older local draft has SHA-256
`1535d63bb497c2d881a2382d77b0cd9b0aa67a44874c61f824a4c165e595ddd0`.
Its preserved location is recorded in [previous-draft.json](previous-draft.json).

## Reproduction and evidence

`verify.ps1` exposes separate restore, dependency verification, Debug build,
peer test, handwritten build/run, signed package, and Release test operations.
Each invocation stops on failure. Debug signing is disabled only for verification;
project signing policy is retained. All invoked builds disable warnings-as-errors
without suppressing warnings. `inspect-package.py` inspects the archive without
installing a beta package into any store. Signing and clipboard operations may
require their narrowly scoped host approvals.

- [Dependency provenance](package-provenance.json)
- [Signature verification](package-signatures.log)
- [Debug solution build](debug-build.log)
- [Handwritten results](handwritten.log)
- [Nemesis source results](nemesis.log)
- [Signed Release build](release-build.log)
- [Pack](pack.log)
- [Strong-name verification](strong-name.log)
- [Signed Release results](release-nemesis.log)
- [Package inspection](package-inspection.json)
- [Final verification summary](verification.json)
- [Working-tree source diff](source-changes.diff)

Starting source commit: `4b228c0`, plus the developer's corrected event raisers
and subsequent handwritten callback update. The candidate was built from the
reviewable working tree. No staging, commits, branch changes, remote access,
or publication were performed.

## Proposed commit

```text
Prepare XBoundObject 2.1.3-beta.0 with guarded binding events

Preserve the ObjectBound payload contract and add BoundObjectChanged with
per-attribute reentrancy guards. Document event roles and failure behavior,
adapt peer verification, and record source and signed-package checks.
```
