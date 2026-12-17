using System.Collections.Specialized;
using System.Xml.Linq;
using IVSoftware.Portable.Common.Exceptions;
using IVSoftware.Portable.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XBoundObject.Nemesis.Tests;

/// <summary>
/// Nemesis-generated verification that strict overwrite diagnostics preserve both lookup directions.
/// </summary>
/// <remarks>
/// - Authorship: Nemesis; peer verification alongside the handwritten suite.
/// - Covers handled and unhandled Common diagnostics, cancellation, and an ordinary replacement.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class Nemesis_StrictOverwriteDiagnosticTests
{
    private enum ID { Original, Replacement }

    [DataTestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void StrictOverwritePreservesMappingsWhenDiagnosticIsHandledOrThrown(bool reverse, bool handled)
    {
        var lookup = new DualKeyLookup();
        var original = new XElement("original");
        var replacement = new XElement("replacement");
        lookup[ID.Original] = original;
        var changes = new List<NotifyCollectionChangedAction>();
        lookup.CollectionChanged += (_, args) => changes.Add(args.Action);
        var overwriteRequests = 0;
        lookup.BeforeModifyMapping += (_, _) => overwriteRequests++;
        var diagnostics = new List<Throw>();

        void OnDiagnostic(object? sender, Throw signal)
        {
            if (!ReferenceEquals(sender, lookup)) return;
            Assert.AreEqual(ThrowOrAdvise.ThrowHard, signal.Mode);
            Assert.IsInstanceOfType<InvalidOperationException>(signal.Exception);
            Assert.AreEqual("Cannot overwrite existing mapping with a different value when 'throw' is set.", signal.Message);
            Assert.IsFalse(signal.Handled);
            diagnostics.Add(signal);
            signal.Handled = handled;
        }

        void Overwrite(bool strict)
        {
            if (reverse) lookup[original, strict] = ID.Replacement;
            else lookup[ID.Original, strict] = replacement;
        }

        void AssertOriginalPair()
        {
            Assert.AreSame(original, lookup[ID.Original]);
            Assert.AreEqual(ID.Original, lookup[original]);
            Assert.IsNull(lookup[ID.Replacement]);
            Assert.IsNull(lookup[replacement]);
            Assert.AreEqual(1, lookup.Count);
            Assert.AreEqual(0, changes.Count);
        }

        Throw.BeginThrowOrAdvise += OnDiagnostic;
        try
        {
            if (handled) Overwrite(strict: true);
            else Assert.ThrowsException<InvalidOperationException>(() => Overwrite(strict: true));

            AssertOriginalPair();
            Assert.AreEqual(1, overwriteRequests);
            Assert.AreEqual(1, diagnostics.Count);
            Assert.AreEqual(handled, diagnostics[0].Handled);

            EventHandler<BeforeModifyMappingCancelEventArgs> cancel = (_, args) => args.Cancel = true;
            lookup.BeforeModifyMapping += cancel;
            try { Overwrite(strict: true); }
            finally { lookup.BeforeModifyMapping -= cancel; }
            AssertOriginalPair();
            Assert.AreEqual(2, overwriteRequests);
            Assert.AreEqual(1, diagnostics.Count, "Cancellation must occur before a strict failure is signaled.");

            Overwrite(strict: false);
            var expectedID = reverse ? ID.Replacement : ID.Original;
            var expectedElement = reverse ? original : replacement;
            Assert.AreSame(expectedElement, lookup[expectedID]);
            Assert.AreEqual(expectedID, lookup[expectedElement]);
            if (reverse) Assert.IsNull(lookup[ID.Original]);
            else Assert.IsNull(lookup[original]);
            Assert.AreEqual(1, lookup.Count);
            Assert.AreEqual(3, overwriteRequests);
            Assert.AreEqual(1, diagnostics.Count);
            CollectionAssert.AreEqual(new[]
            {
                NotifyCollectionChangedAction.Remove,
                NotifyCollectionChangedAction.Add,
            }, changes);
        }
        finally { Throw.BeginThrowOrAdvise -= OnDiagnostic; }
    }
}
