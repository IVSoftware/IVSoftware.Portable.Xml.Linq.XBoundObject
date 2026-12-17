# XBoundObject 2.1.3-beta.0 release verification

Verified December 17, 2026 on ASTRALIS. The local package is prepared; publication
and source preservation remain with the developer. No Git state or remote data
was changed. The starting checkout was clean at `9366d00`.

## Release changes

- The project was already versioned `2.1.3-beta.0`; its version was preserved.
- Added release notes to the package metadata and packaged README. Corrected
  `Authors`/`Owners` property names so the package records Thomas C. Gregor.
- Both strict DualKeyLookup overwrite paths now return after a handled Common
  `ThrowHard` diagnostic. They preserve the original pair in both dictionaries
  and publish no collection changes. Cancellation still precedes the diagnostic;
  unhandled diagnostics still throw `InvalidOperationException`.
- Removed reentrant `ObjectBound` publication from the `Tag` setter, restoring
  the silent assignment behavior observed in the published `2.1.2-rc` assembly.
  Binding helpers retain notification ownership. The source's equality guard
  and non-nullable `object` declaration remain in place.
- Added four Nemesis regression rows without editing existing tests or snapshots.
  They cover both lookup directions, handled/unhandled diagnostics, cancellation,
  unchanged state, notification absence, and a subsequent ordinary replacement.

## Results

| Check | Result |
| --- | --- |
| Offline solution restore | Passed |
| Installed package verification | 52 identities; archive/content hashes, signatures, and extracted files checked |
| Debug solution build | Passed, 0 errors, 141 warnings retained |
| Handwritten source suite | 38 passed, 0 failed, 0 skipped |
| Nemesis source suite | 16 passed, 0 failed, 0 skipped |
| Signed Release library build and local pack | Passed using the existing external PFX and Windows signing store |
| Forced strong-name verification (`sn -vf`) | Passed; public key token `becf53b24b0b41eb` |
| Nemesis against signed Release DLL | 16 passed; copied DLL SHA-256 matches the packaged DLL |
| Package metadata/content inspection | Passed |

There are **54 source cases** (38 handwritten + 16 Nemesis). The Release run
repeats the 16 Nemesis cases and is not an additional set of unique cases.
The historical suite references published `2.0.3`; it compiled in the solution
but was not run or counted as verification of this release.

All IVSoftware dependencies were verified as canonical nuget.org contents.
Two existing non-IVSoftware witnesses retain their established Microsoft SDK
source: `Newtonsoft.Json/13.0.1` and `System.Reflection.Metadata/1.6.0` from
`C:\Program Files (x86)\Microsoft SDKs\NuGetPackages\`. Offline certificate
revocation limitations are retained in the signature log. No package was
retrieved online, installed into a feed, or published.

## Artifact

Package:
`IVSoftware.Portable.Xml.Linq.XBoundObject/bin/Release/IVSoftware.Portable.Xml.Linq.XBoundObject.2.1.3-beta.0.nupkg`

- Package SHA-256: `1535d63bb497c2d881a2382d77b0cd9b0aa67a44874c61f824a4c165e595ddd0`
- Packaged DLL SHA-256: `7d076aec68a2326e6a3cb9423b2e5c22f5199d89b6870d8d875ce8e92788a6b3`
- Assembly version: `2.1.3.0`; strong-name signed with the existing public key.
- Target: `netstandard2.0`.
- Dependencies unchanged: Common `1.1.2`, Disposable `2.0.0`, Threading `2.0.0`,
  WatchdogTimer `2.0.0-rc`.
- The archive contains the library DLL, README, clickable-object subread, icon,
  and NuGet metadata. No signing keys, test artifacts, or source copies are packed.
- Strong-name signing applies to the assembly. This local archive has not received
  a nuget.org repository signature.

## Recovery evidence

The new strict-overwrite cases first produced two failures for the handled paths;
the unhandled paths passed. After the two return guards, all four rows passed.

The initial complete Nemesis run exposed a stack overflow in the existing binding
upgrade case. The published `2.1.2-rc` Tag setter's IL is a field assignment and
return, with no notification call. Restoring silent assignment resolved that case.

The legacy handwritten project required a full invocation-scoped rebuild with
the direct MSTest runner enabled. Its older dependency manifest omitted the
adapter despite the DLL being installed. No test source/project was changed.
The full suite then needed narrowly approved desktop clipboard access for its
existing STA helpers, which write synthetic diagnostic output to the clipboard.

The first sandboxed signed build reported `MSB3325/MSB3321`. A narrowly approved
normal-context build using the existing external signing setup succeeded. Keys
were not exported or copied into the repository or package. No unsuccessful
build was packed.

## Reproduction and logs

`verify.ps1` exposes one operation per invocation and stops on a nonzero result.
Use `Restore`, `VerifyPackages`, `Build`, `Test`, `Handwritten`, `SignedPackage`,
and `ReleaseTests` as applicable. Signing and desktop clipboard access may need
the same narrow host approvals. `SignedPackage` refuses to overwrite an existing
release artifact. Dependency provenance must pass before building. Ordinary
Debug checks disable assembly signing; all generated build invocations keep
warnings visible and disable warnings-as-errors without changing project policy.

- [Package provenance](package-provenance.json)
- [Signature verification](package-signatures.log)
- [Debug build](debug-build.log)
- [Handwritten results](handwritten-desktop.log)
- [Nemesis source results](nemesis.log)
- [Before-fix strict-overwrite results](strict-before.log)
- [Signed Release build](release-build.log)
- [Pack](pack.log)
- [Strong-name verification](strong-name.log)
- [Signed Release test results](release-nemesis.log)
- [Package inspection](package-inspection.json)

## Proposed commit

```text
Prepare XBoundObject 2.1.3-beta.0 release

Preserve mappings after handled strict-overwrite diagnostics and prevent
recursive ObjectBound notifications during Tag upgrades. Add regression
coverage, release notes, corrected author metadata, and release verification.
```
