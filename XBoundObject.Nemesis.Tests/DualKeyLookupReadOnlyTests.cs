using System.Collections;
using System.Collections.Specialized;
using System.Xml.Linq;
using IVSoftware.Portable.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XBoundObject.Nemesis.Tests;

[TestClass]
public class DualKeyLookupReadOnlyTests
{
    private enum ID { A, B, Missing }

    [DualKeyLookupIgnore]
    private enum Ignored { Skip }

    [TestMethod]
    public void BothPublicDirectionsExposeStoredPairsAndMissingKeySemantics()
    {
        var concrete = new DualKeyLookup();
        IDualKeyLookup lookup = concrete;
        IReadOnlyEnumToXElementDictionary forward = (IReadOnlyEnumToXElementDictionary)lookup;
        IReadOnlyXElementToEnumDictionary reverse = (IReadOnlyXElementToEnumDictionary)lookup;
        IReadOnlyDictionary<Enum, XElement> standardForward = forward;
        IReadOnlyDictionary<XElement, Enum> standardReverse = reverse;
        var first = new XElement("first");
        var second = new XElement("second");
        var missing = new XElement("missing");

        AssertDirections(forward, reverse);
        concrete[ID.A] = first;
        concrete[second] = ID.B;

        Assert.AreSame(first, standardForward[ID.A]);
        Assert.AreEqual(ID.B, standardReverse[second]);
        Assert.IsTrue(forward.ContainsKey(ID.A));
        Assert.IsTrue(reverse.ContainsKey(first));
        Assert.IsTrue(forward.TryGetValue(ID.B, out var element));
        Assert.AreSame(second, element);
        Assert.IsTrue(reverse.TryGetValue(first, out var id));
        Assert.AreEqual(ID.A, id);
        Assert.IsFalse(forward.ContainsKey(ID.Missing));
        Assert.IsFalse(reverse.ContainsKey(missing));
        Assert.IsFalse(forward.TryGetValue(ID.Missing, out element));
        Assert.IsNull(element);
        Assert.IsFalse(reverse.TryGetValue(missing, out id));
        Assert.IsNull(id);
        Assert.ThrowsException<KeyNotFoundException>(() => _ = forward[ID.Missing]);
        Assert.ThrowsException<KeyNotFoundException>(() => _ = reverse[missing]);
        Assert.IsNull(concrete[ID.Missing]);
        Assert.IsNull(concrete[missing]);
        Assert.ThrowsException<KeyNotFoundException>(() => _ = concrete[ID.Missing, true]);
        Assert.ThrowsException<KeyNotFoundException>(() => _ = concrete[missing, true]);
        AssertDirections(forward, reverse, (ID.A, first), (ID.B, second));
    }

    [TestMethod]
    public void PreviouslyAcquiredViewsAndCollectionsFollowBothMutationDirections()
    {
        var concrete = new DualKeyLookup();
        var forward = (IReadOnlyEnumToXElementDictionary)concrete;
        var reverse = (IReadOnlyXElementToEnumDictionary)concrete;
        var enumKeys = forward.Keys;
        var elements = forward.Values;
        var elementKeys = reverse.Keys;
        var ids = reverse.Values;
        var first = new XElement("first");
        var replacement = new XElement("replacement");
        var second = new XElement("second");

        void Check(params (Enum Id, XElement Element)[] expected)
        {
            AssertDirections(forward, reverse, expected);
            CollectionAssert.AreEquivalent(expected.Select(pair => pair.Id).ToArray(), enumKeys.ToArray());
            CollectionAssert.AreEquivalent(expected.Select(pair => pair.Element).ToArray(), elements.ToArray());
            CollectionAssert.AreEquivalent(expected.Select(pair => pair.Element).ToArray(), elementKeys.ToArray());
            CollectionAssert.AreEquivalent(expected.Select(pair => pair.Id).ToArray(), ids.ToArray());
        }

        Check();
        concrete[ID.A] = first;
        Check((ID.A, first));
        concrete[ID.A] = replacement;
        Check((ID.A, replacement));
        concrete[replacement] = ID.B;
        Check((ID.B, replacement));
        concrete[ID.B] = null!;
        Check();
        concrete[first] = ID.A;
        concrete[first] = null!;
        Check();
        concrete[ID.A] = first;
        concrete[second] = ID.B;
        Check((ID.A, first), (ID.B, second));
        concrete.Clear();
        Check();
    }

    [TestMethod]
    public void InterfaceSubscriptionPreservesSenderPayloadsAndSilentReads()
    {
        var concrete = new DualKeyLookup();
        IDualKeyLookup lookup = concrete;
        var forward = (IReadOnlyEnumToXElementDictionary)lookup;
        var reverse = (IReadOnlyXElementToEnumDictionary)lookup;
        var events = new List<(object? Sender, NotifyCollectionChangedEventArgs Args)>();
        lookup.CollectionChanged += (sender, args) => events.Add((sender, args));
        var first = new XElement("first");
        var second = new XElement("second");

        concrete[ID.A] = first;
        concrete[ID.A] = first;
        concrete[ID.A] = second;
        concrete[second] = null!;
        concrete.Clear();

        CollectionAssert.AreEqual(new[]
        {
            NotifyCollectionChangedAction.Add,
            NotifyCollectionChangedAction.Remove,
            NotifyCollectionChangedAction.Add,
            NotifyCollectionChangedAction.Remove,
            NotifyCollectionChangedAction.Reset,
        }, events.Select(entry => entry.Args.Action).ToArray());
        Assert.IsTrue(events.All(entry => ReferenceEquals(concrete, entry.Sender)));
        Assert.AreEqual(new KeyValuePair<Enum, XElement>(ID.A, first), events[0].Args.NewItems![0]);
        Assert.AreEqual(new KeyValuePair<Enum, XElement>(ID.A, first), events[1].Args.OldItems![0]);
        Assert.AreEqual(new KeyValuePair<Enum, XElement>(ID.A, second), events[2].Args.NewItems![0]);
        Assert.AreEqual(new KeyValuePair<Enum, XElement>(ID.A, second), events[3].Args.OldItems![0]);
        Assert.IsNull(events[4].Args.NewItems);
        Assert.IsNull(events[4].Args.OldItems);

        events.Clear();
        AssertDirections(forward, reverse);
        Assert.IsFalse(forward.ContainsKey(ID.Missing));
        Assert.IsFalse(reverse.ContainsKey(first));
        Assert.IsFalse(forward.TryGetValue(ID.Missing, out _));
        Assert.IsFalse(reverse.TryGetValue(first, out _));
        Assert.ThrowsException<KeyNotFoundException>(() => _ = forward[ID.Missing]);
        Assert.ThrowsException<KeyNotFoundException>(() => _ = reverse[first]);
        Assert.AreEqual(0, events.Count);

        concrete[ID.A] = first;
        events.Clear();
        AssertDirections(forward, reverse, (ID.A, first));
        Assert.IsTrue(forward.ContainsKey(ID.A));
        Assert.IsTrue(reverse.ContainsKey(first));
        Assert.IsTrue(forward.TryGetValue(ID.A, out _));
        Assert.IsTrue(reverse.TryGetValue(first, out _));
        Assert.AreEqual(0, events.Count);
    }

    [TestMethod]
    public void NonGenericEnumerationAlwaysUsesEnumToElementPairs()
    {
        var concrete = new DualKeyLookup();
        var element = new XElement("first");
        concrete[ID.A] = element;
        var reverse = (IReadOnlyXElementToEnumDictionary)concrete;

        var forwardPair = ((IEnumerable)concrete).Cast<object>().Single();
        var reverseNonGenericPair = ((IEnumerable)reverse).Cast<object>().Single();
        Assert.AreEqual(new KeyValuePair<Enum, XElement>(ID.A, element), forwardPair);
        Assert.AreEqual(forwardPair, reverseNonGenericPair);
        Assert.AreEqual(new KeyValuePair<XElement, Enum>(element, ID.A), reverse.Single());
    }

    [TestMethod]
    public void InterfaceIndexersRetainStrictVirtualGetterDispatch()
    {
        var concrete = new ObservedLookup();
        var element = new XElement("first");
        concrete[ID.A] = element;
        concrete.Reads.Clear();
        var forward = (IReadOnlyEnumToXElementDictionary)concrete;
        var reverse = (IReadOnlyXElementToEnumDictionary)concrete;

        Assert.AreSame(element, forward[ID.A]);
        Assert.AreEqual(ID.A, reverse[element]);
        CollectionAssert.AreEqual(new[] { "Enum:True", "XElement:True" }, concrete.Reads.ToArray());
    }

    [TestMethod]
    public void AdmissionAndCanceledOrStrictOverwritesPreserveReadOnlyViews()
    {
        var concrete = new DualKeyLookup();
        var forward = (IReadOnlyEnumToXElementDictionary)concrete;
        var reverse = (IReadOnlyXElementToEnumDictionary)concrete;
        var first = new XElement("first");
        var second = new XElement("second");
        concrete[ID.A] = first;
        var notifications = 0;
        concrete.CollectionChanged += (_, _) => notifications++;
        EventHandler<BeforeModifyMappingCancelEventArgs> cancel = (_, args) => args.Cancel = true;
        concrete.BeforeModifyMapping += cancel;

        concrete[ID.A] = second;
        concrete[first] = ID.B;
        concrete[Ignored.Skip] = second;
        concrete[second] = Ignored.Skip;
        AssertDirections(forward, reverse, (ID.A, first));
        Assert.AreEqual(0, notifications);

        concrete.BeforeModifyMapping -= cancel;
        Assert.ThrowsException<InvalidOperationException>(() => concrete[ID.A, true] = second);
        Assert.ThrowsException<InvalidOperationException>(() => concrete[first, true] = ID.B);
        AssertDirections(forward, reverse, (ID.A, first));
        Assert.AreEqual(0, notifications);
    }

    private static void AssertDirections(
        IReadOnlyEnumToXElementDictionary forward,
        IReadOnlyXElementToEnumDictionary reverse,
        params (Enum Id, XElement Element)[] expected)
    {
        Assert.AreEqual(expected.Length, forward.Count);
        Assert.AreEqual(expected.Length, reverse.Count);
        CollectionAssert.AreEquivalent(expected.Select(pair => pair.Id).ToArray(), forward.Keys.ToArray());
        CollectionAssert.AreEquivalent(expected.Select(pair => pair.Element).ToArray(), forward.Values.ToArray());
        CollectionAssert.AreEquivalent(expected.Select(pair => pair.Element).ToArray(), reverse.Keys.ToArray());
        CollectionAssert.AreEquivalent(expected.Select(pair => pair.Id).ToArray(), reverse.Values.ToArray());
        CollectionAssert.AreEquivalent(
            expected.Select(pair => new KeyValuePair<Enum, XElement>(pair.Id, pair.Element)).ToArray(),
            forward.ToArray());
        CollectionAssert.AreEquivalent(
            expected.Select(pair => new KeyValuePair<XElement, Enum>(pair.Element, pair.Id)).ToArray(),
            reverse.ToArray());
        foreach (var pair in expected)
        {
            Assert.AreSame(pair.Element, forward[pair.Id]);
            Assert.AreEqual(pair.Id, reverse[pair.Element]);
        }
    }

    private sealed class ObservedLookup : DualKeyLookup
    {
        public List<string> Reads { get; } = new();

        public override XElement this[Enum key, bool @throw = false]
        {
            get
            {
                Reads.Add("Enum:" + @throw);
                return base[key, @throw];
            }
            set => base[key, @throw] = value;
        }

        public override Enum this[XElement key, bool @throw = false]
        {
            get
            {
                Reads.Add("XElement:" + @throw);
                return base[key, @throw];
            }
            set => base[key, @throw] = value;
        }
    }
}
