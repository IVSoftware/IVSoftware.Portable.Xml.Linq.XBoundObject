using System.Collections.Specialized;
using System.Xml.Linq;
using IVSoftware.Portable.Xml.Linq;
using IVSoftware.Portable.Xml.Linq.XBoundObject;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XBoundObject.Nemesis.Tests;

/// <summary>
/// Nemesis-generated verification of mapping admission, reusable declarations, and binding-time upgrades.
/// </summary>
/// <remarks>
/// - Authorship: Nemesis; peer verification alongside the handwritten suite.
/// - Synthetic enum declarations and XML only; static event subscriptions are scoped to each test.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class Nemesis_DualKeyLookupIgnoreTests
{
    enum Ordinary { Keep, Other }

    [DualKeyLookupIgnore]
    enum Ignored { Apply, Cancel }

    [TestMethod]
    public void IgnoredWritesAreSilentInBothDirectionsAndPreserveExistingMappings()
    {
        var lookup = new DualKeyLookup();
        var kept = new XElement("kept");
        var ignoredA = new XElement("ignoredA");
        var ignoredB = new XElement("ignoredB");
        var events = new List<string>();
        lookup.CollectionChanged += (sender, e) =>
        {
            Assert.AreSame(lookup, sender);
            events.Add(e.Action.ToString());
        };
        var overwrites = 0;
        lookup.BeforeModifyMapping += (_, _) => overwrites++;

        lookup[Ordinary.Keep] = kept;
        lookup[Ignored.Apply, true] = ignoredA;
        lookup[Ignored.Apply, true] = ignoredB;
        lookup[ignoredA, true] = Ignored.Cancel;
        lookup[kept, true] = Ignored.Apply;

        Assert.AreEqual(1, lookup.Count);
        Assert.AreSame(kept, lookup[Ordinary.Keep]);
        Assert.AreEqual(Ordinary.Keep, lookup[kept]);
        Assert.IsNull(lookup[Ignored.Apply]);
        Assert.IsNull(lookup[Ignored.Cancel]);
        Assert.IsNull(lookup[ignoredA]);
        Assert.IsNull(lookup[ignoredB]);
        Assert.AreEqual("Add", string.Join(",", events));
        Assert.AreEqual(0, overwrites);

        lookup[Ordinary.Keep] = null!;
        Assert.AreEqual(0, lookup.Count);
        Assert.AreEqual("Add,Remove", string.Join(",", events));
    }

    [TestMethod]
    public void BaseTypedIndexersDispatchPolicyBeforeOverwriteAndAlwaysAllowRemoval()
    {
        var policy = new AdmissionLookup();
        DualKeyLookup lookup = policy;
        var first = new XElement("first");
        var second = new XElement("second");
        var changes = new List<NotifyCollectionChangedAction>();
        lookup.CollectionChanged += (_, e) => changes.Add(e.Action);
        lookup[Ordinary.Keep] = first;
        lookup[second] = Ordinary.Other;

        policy.Allow = false;
        lookup[Ordinary.Keep, true] = second;
        lookup[second, true] = Ordinary.Keep;
        Assert.AreSame(first, lookup[Ordinary.Keep]);
        Assert.AreSame(second, lookup[Ordinary.Other]);
        Assert.AreEqual(Ordinary.Keep, lookup[first]);
        Assert.AreEqual(Ordinary.Other, lookup[second]);
        Assert.AreEqual(2, lookup.Count);
        Assert.AreEqual(2, changes.Count);
        Assert.AreEqual(4, policy.AdmissionCalls);

        lookup[Ordinary.Keep] = null!;
        lookup[second] = null!;
        Assert.AreEqual(0, lookup.Count);
        Assert.AreEqual(4, policy.AdmissionCalls, "Removal must bypass admission.");
        Assert.AreEqual(3, policy.EnumWrites);
        Assert.AreEqual(3, policy.ElementWrites);
        Assert.AreEqual("Add,Add,Remove,Remove", string.Join(",", changes));
    }

    [TestMethod]
    public void ReusedEnumKeepsEachXmlIdentityWithoutPublishingDuplicateLookupEntries()
    {
        var admitted = new List<Enum>();
        void OnBound(object sender, ObjectBoundEventArgs e)
        {
            if (sender is XElement root && root.To<Type>() == typeof(ReuseRoot) &&
                e.BoundObject is XBoundAttribute { Tag: DualKeyLookup lookup })
            {
                lookup.CollectionChanged += (_, change) =>
                {
                    Assert.AreEqual(NotifyCollectionChangedAction.Add, change.Action);
                    admitted.Add(((KeyValuePair<Enum, XElement>)change.NewItems![0]!).Key);
                };
            }
        }

        XBoundAttribute.ObjectBound += OnBound;
        XElement tree;
        try { tree = typeof(ReuseRoot).BuildNestedEnum(); }
        finally { XBoundAttribute.ObjectBound -= OnBound; }

        var actual = string.Join("\n", tree.Descendants().Select(node =>
        {
            var id = node.To<Enum>();
            return $"{id.GetType().Name}.{id}";
        }));
        const string expected = "ReuseRoot.Left\nLeft.SharedActions\nSharedActions.Apply\nSharedActions.Cancel\nReuseRoot.Right\nRight.SharedActions\nSharedActions.Apply\nSharedActions.Cancel";
        Assert.AreEqual(expected, actual);
        var lookup = tree.To<DualKeyLookup>();
        Assert.AreEqual(4, lookup.Count);
        Assert.AreEqual("ReuseRoot.Left,Left.SharedActions,ReuseRoot.Right,Right.SharedActions",
            string.Join(",", admitted.Select(id => $"{id.GetType().Name}.{id}")));
        Assert.IsNull(lookup[SharedActions.Apply]);
        Assert.IsNull(lookup[SharedActions.Cancel]);
        var repeated = tree.Descendants().Where(node => Equals(node.To<Enum>(), SharedActions.Apply)).ToArray();
        Assert.AreEqual(2, repeated.Length);
        Assert.AreNotSame(repeated[0], repeated[1]);
        Assert.IsNull(lookup[repeated[0]]);
        Assert.IsNull(lookup[repeated[1]]);
    }

    [TestMethod]
    public void BuilderPopulatesTheLookupUpgradedByObjectBound()
    {
        UpgradeLookup? replacement = null;
        DualKeyLookup? original = null;
        XBoundAttribute? binding = null;
        var upgrades = 0;
        void OnBound(object sender, ObjectBoundEventArgs e)
        {
            if (sender is XElement root && root.To<Type>() == typeof(UpgradeRoot) &&
                e.BoundObject is XBoundAttribute { Tag: DualKeyLookup lookup } attribute)
            {
                upgrades++;
                Assert.AreEqual(0, lookup.Count, "Upgrade must precede the first registration.");
                original = lookup;
                binding = attribute;
                attribute.Tag = replacement = new UpgradeLookup();
            }
        }

        XBoundAttribute.ObjectBound += OnBound;
        XElement tree;
        try { tree = typeof(UpgradeRoot).BuildNestedEnum(); }
        finally { XBoundAttribute.ObjectBound -= OnBound; }

        Assert.AreEqual(1, upgrades);
        Assert.AreSame(replacement, tree.To<DualKeyLookup>());
        Assert.AreSame(binding, tree.Attributes().OfType<XBoundAttribute>().Single(attribute => ReferenceEquals(attribute.Tag, replacement)));
        Assert.AreEqual(0, original!.Count, "The retired lookup must never receive writes.");
        Assert.AreEqual(2, replacement!.AdmissionCalls);
        Assert.AreEqual(1, replacement.Count);
        var accepted = tree.Elements().Single(node => Equals(node.To<Enum>(), UpgradeRoot.Accept));
        var rejected = tree.Elements().Single(node => Equals(node.To<Enum>(), UpgradeRoot.Reject));
        Assert.AreSame(accepted, replacement[UpgradeRoot.Accept]);
        Assert.AreEqual(UpgradeRoot.Accept, replacement[accepted]);
        Assert.IsNull(replacement[UpgradeRoot.Reject]);
        Assert.IsNull(replacement[rejected]);
    }

    private sealed class AdmissionLookup : DualKeyLookup
    {
        public bool Allow { get; set; } = true;
        public int AdmissionCalls { get; private set; }
        public int EnumWrites { get; private set; }
        public int ElementWrites { get; private set; }

        protected override bool CanAddMapping(Enum id, XElement element)
        {
            AdmissionCalls++;
            return Allow && base.CanAddMapping(id, element);
        }

        public override XElement this[Enum key, bool @throw = false]
        {
            get => base[key, @throw];
            set { EnumWrites++; base[key, @throw] = value; }
        }

        public override Enum this[XElement key, bool @throw = false]
        {
            get => base[key, @throw];
            set { ElementWrites++; base[key, @throw] = value; }
        }
    }

    private sealed class UpgradeLookup : DualKeyLookup
    {
        public int AdmissionCalls { get; private set; }

        protected override bool CanAddMapping(Enum id, XElement element)
        {
            AdmissionCalls++;
            return !Equals(id, UpgradeRoot.Reject) && base.CanAddMapping(id, element);
        }
    }
}

enum ReuseRoot { Left, Right }
enum Left { SharedActions }
enum Right { SharedActions }

[DualKeyLookupIgnore]
enum SharedActions { Apply, Cancel }

enum UpgradeRoot { Accept, Reject }
