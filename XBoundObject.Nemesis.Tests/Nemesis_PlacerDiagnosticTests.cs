using System.Xml.Linq;
using IVSoftware.Portable.Disposable;
using IVSoftware.Portable.Common.Exceptions;
using IVSoftware.Portable.Xml.Linq.XBoundObject.Placement;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XBoundObject.Nemesis.Tests;

/// <summary>
/// Nemesis-generated verification of observable, nonfatal FindOrAssert diagnostics.
/// </summary>
/// <remarks>
/// - Authorship: Nemesis; peer verification alongside the handwritten suite.
/// - Observes the Common signal without changing its default handling state.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class Nemesis_PlacerDiagnosticTests
{
    [TestMethod]
    public void MissingPathSignalsSoftlyWithoutMutationAndPreservesOtherModes()
    {
        var existing = new XElement("node", new XAttribute("text", "present"));
        var root = new XElement("root", existing);
        var before = root.ToString(SaveOptions.DisableFormatting);
        var diagnostics = new List<(object? Sender, Throw Signal)>();
        void OnDiagnostic(object? sender, Throw signal)
        {
            if (sender is Placer && signal.Exception is KeyNotFoundException &&
                signal.Message == "Missing paths identified.")
            {
                diagnostics.Add((sender, signal));
            }
        }

        using var subscription = this.WithOnDispose(
            onInit: (_, _) => Throw.BeginThrowOrAdvise += OnDiagnostic,
            onDispose: (_, _) => Throw.BeginThrowOrAdvise -= OnDiagnostic);

        var missing = new Placer(root, "missing", mode: PlacerMode.FindOrAssert);
        Assert.AreEqual(PlacerResult.Assert, missing.PlacerResult);
        Assert.IsNull(missing.XResult);
        Assert.AreEqual(before, root.ToString(SaveOptions.DisableFormatting));
        Assert.AreEqual(1, diagnostics.Count, "The diagnostic must remain observable.");
        Assert.AreSame(missing, diagnostics[0].Sender);
        Assert.AreEqual(ThrowOrAdvise.ThrowSoft, diagnostics[0].Signal.Mode);
        Assert.IsTrue(diagnostics[0].Signal.Handled, "ThrowSoft is nonfatal by default.");

        var found = new Placer(root, "present", mode: PlacerMode.FindOrAssert);
        Assert.AreEqual(PlacerResult.Exists, found.PlacerResult);
        Assert.AreSame(existing, found.XResult);
        var partial = new Placer(root, "missing", mode: PlacerMode.FindOrPartial);
        Assert.AreEqual(PlacerResult.Partial, partial.PlacerResult);
        Assert.AreSame(root, partial.XResult);
        Assert.ThrowsException<KeyNotFoundException>(() =>
            new Placer(root, "missing", mode: PlacerMode.FindOrThrow));
        Assert.AreEqual(2, diagnostics.Count, "FindOrThrow must publish its hard diagnostic before throwing.");
        Assert.AreEqual(ThrowOrAdvise.ThrowHard, diagnostics[1].Signal.Mode);
        Assert.IsFalse(diagnostics[1].Signal.Handled);
        Assert.AreEqual(before, root.ToString(SaveOptions.DisableFormatting));
    }

    [TestMethod]
    public void HandledFindOrThrowReturnsItsResultWithoutCreatingMissingNodes()
    {
        var root = new XElement("root");
        var before = root.ToString(SaveOptions.DisableFormatting);
        var diagnostics = new List<(object? Sender, Throw Signal)>();
        void OnDiagnostic(object? sender, Throw signal)
        {
            if (sender is Placer && signal.Mode == ThrowOrAdvise.ThrowHard &&
                signal.Exception is KeyNotFoundException && signal.Message == "Missing paths identified.")
            {
                Assert.IsFalse(signal.Handled);
                diagnostics.Add((sender, signal));
                signal.Handled = true;
            }
        }

        using var subscription = this.WithOnDispose(
            onInit: (_, _) => Throw.BeginThrowOrAdvise += OnDiagnostic,
            onDispose: (_, _) => Throw.BeginThrowOrAdvise -= OnDiagnostic);

        var missing = new Placer(root, "missing", mode: PlacerMode.FindOrThrow);
        Assert.AreEqual(1, diagnostics.Count);
        Assert.AreSame(missing, diagnostics[0].Sender);
        Assert.AreEqual(PlacerResult.Throw, missing.PlacerResult);
        Assert.IsNull(missing.XResult);
        Assert.AreEqual(before, root.ToString(SaveOptions.DisableFormatting));
    }
}
