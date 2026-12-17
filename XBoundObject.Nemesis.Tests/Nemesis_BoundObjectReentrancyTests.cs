using System.Xml.Linq;
using IVSoftware.Portable.Common.Exceptions;
using IVSoftware.Portable.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XBoundObject.Nemesis.Tests;

/// <summary>
/// Nemesis-generated verification of per-attribute notification reentrancy and scope recovery.
/// </summary>
/// <remarks>
/// - Authorship: Nemesis; peer verification alongside the handwritten suite.
/// - Static subscriptions are scoped; callbacks record observations for assertions outside dispatch.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class Nemesis_BoundObjectReentrancyTests
{
    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReentrantTagIsRejectedAndLaterChangesStillNotify(bool handleHardDiagnostic)
    {
        var initial = new object();
        var accepted = new object();
        var rejected = new object();
        var later = new object();
        var attribute = new XBoundAttribute("binding", initial);
        var root = new XElement("root", attribute);
        var notifications = new List<(object? Sender, object Payload, object Tag)>();
        var diagnostics = new List<Throw>();
        var bindingNotifications = 0;
        var attemptReentry = true;
        var resumedAfterReentry = false;

        void OnChanged(object? sender, ObjectBoundEventArgs args)
        {
            if (!ReferenceEquals(sender, attribute)) return;
            notifications.Add((sender, args.BoundObject, attribute.Tag));
            if (attemptReentry)
            {
                attemptReentry = false;
                attribute.Tag = rejected;
                resumedAfterReentry = true;
            }
        }

        void OnBound(object? sender, ObjectBoundEventArgs args) => bindingNotifications++;
        void OnDiagnostic(object? sender, Throw signal)
        {
            if (!ReferenceEquals(sender, attribute)) return;
            diagnostics.Add(signal);
            if (signal.Mode == ThrowOrAdvise.ThrowHard && signal.Message == "Reentrancy detected.")
                signal.Handled = handleHardDiagnostic;
        }

        XBoundAttribute.BoundObjectChanged += OnChanged;
        XBoundAttribute.ObjectBound += OnBound;
        Throw.BeginThrowOrAdvise += OnDiagnostic;
        try
        {
            attribute.Tag = accepted;
            Assert.AreSame(accepted, attribute.Tag, "The callback must not replace the accepted outer value.");
            Assert.AreEqual(1, notifications.Count);
            Assert.AreSame(attribute, notifications[0].Sender);
            Assert.AreSame(root, ((XBoundAttribute)notifications[0].Sender!).Parent);
            Assert.AreSame(accepted, notifications[0].Payload);
            Assert.AreSame(accepted, notifications[0].Tag);
            Assert.AreEqual(handleHardDiagnostic, resumedAfterReentry);
            Assert.AreEqual(handleHardDiagnostic ? 1 : 2, diagnostics.Count);
            Assert.AreEqual(ThrowOrAdvise.ThrowHard, diagnostics[0].Mode);
            Assert.IsInstanceOfType<InvalidOperationException>(diagnostics[0].Exception);
            Assert.AreEqual("Reentrancy detected.", diagnostics[0].Message);
            if (!handleHardDiagnostic)
            {
                Assert.AreEqual("RaiseBoundObjectChanged", diagnostics[1].MessageId);
                Assert.IsTrue(diagnostics[1].Handled);
                Assert.AreSame(diagnostics[0].Exception, diagnostics[1].Exception);
            }

            attribute.Tag = later;
            Assert.AreSame(later, attribute.Tag);
            Assert.AreEqual(2, notifications.Count, "Disposal must release the guard for a later change.");
            Assert.AreSame(later, notifications[1].Tag);
            Assert.AreSame(later, notifications[1].Payload);
            Assert.AreEqual(handleHardDiagnostic ? 1 : 2, diagnostics.Count);
            Assert.AreEqual(0, bindingNotifications, "Tag changes must use their separate notification route.");
        }
        finally
        {
            Throw.BeginThrowOrAdvise -= OnDiagnostic;
            XBoundAttribute.ObjectBound -= OnBound;
            XBoundAttribute.BoundObjectChanged -= OnChanged;
        }
    }

    [TestMethod]
    public void DifferentAttributesCanNestWhileCycleBackToActiveAttributeIsRejected()
    {
        var first = new XBoundAttribute("first", new object());
        var second = new XBoundAttribute("second", new object());
        var root = new XElement("root", first, second);
        var firstAccepted = new object();
        var secondAccepted = new object();
        var rejected = new object();
        var firstLater = new object();
        var secondLater = new object();
        var notifications = new List<XBoundAttribute>();
        var diagnostics = new List<Throw>();
        var createCycle = true;

        void OnChanged(object? sender, ObjectBoundEventArgs args)
        {
            if (sender is not XBoundAttribute attribute ||
                (!ReferenceEquals(attribute, first) && !ReferenceEquals(attribute, second))) return;
            notifications.Add(attribute);
            if (createCycle && ReferenceEquals(attribute, first)) second.Tag = secondAccepted;
            else if (createCycle && ReferenceEquals(attribute, second))
            {
                createCycle = false;
                first.Tag = rejected;
            }
        }

        void OnDiagnostic(object? sender, Throw signal)
        {
            if (!ReferenceEquals(sender, first) || signal.Message != "Reentrancy detected.") return;
            diagnostics.Add(signal);
            signal.Handled = true;
        }

        XBoundAttribute.BoundObjectChanged += OnChanged;
        Throw.BeginThrowOrAdvise += OnDiagnostic;
        try
        {
            first.Tag = firstAccepted;
            Assert.AreSame(firstAccepted, first.Tag);
            Assert.AreSame(secondAccepted, second.Tag);
            CollectionAssert.AreEqual(new[] { first, second }, notifications);
            Assert.AreEqual(1, diagnostics.Count);
            Assert.AreEqual(ThrowOrAdvise.ThrowHard, diagnostics[0].Mode);

            first.Tag = firstLater;
            second.Tag = secondLater;
            Assert.AreSame(firstLater, first.Tag);
            Assert.AreSame(secondLater, second.Tag);
            CollectionAssert.AreEqual(new[] { first, second, first, second }, notifications);
            Assert.AreEqual(1, diagnostics.Count);
            Assert.AreSame(root, first.Parent);
            Assert.AreSame(root, second.Parent);
        }
        finally
        {
            Throw.BeginThrowOrAdvise -= OnDiagnostic;
            XBoundAttribute.BoundObjectChanged -= OnChanged;
        }
    }

    [TestMethod]
    public void SubscriberFailureIsReportedSoftlyAndDoesNotLatchTheGuard()
    {
        var attribute = new XBoundAttribute("binding", new object());
        var root = new XElement("root", attribute);
        var accepted = new object();
        var later = new object();
        var failure = new InvalidOperationException("Synthetic subscriber failure.");
        var diagnostics = new List<Throw>();
        var failOnce = true;
        var secondSubscriberCalls = 0;

        void OnFirst(object? sender, ObjectBoundEventArgs args)
        {
            if (ReferenceEquals(sender, attribute) && failOnce)
            {
                failOnce = false;
                throw failure;
            }
        }

        void OnSecond(object? sender, ObjectBoundEventArgs args)
        {
            if (ReferenceEquals(sender, attribute)) secondSubscriberCalls++;
        }

        void OnDiagnostic(object? sender, Throw signal)
        {
            if (ReferenceEquals(sender, attribute)) diagnostics.Add(signal);
        }

        XBoundAttribute.BoundObjectChanged += OnFirst;
        XBoundAttribute.BoundObjectChanged += OnSecond;
        Throw.BeginThrowOrAdvise += OnDiagnostic;
        try
        {
            attribute.Tag = accepted;
            Assert.AreSame(accepted, attribute.Tag);
            Assert.AreEqual(1, diagnostics.Count);
            Assert.AreSame(failure, diagnostics[0].Exception);
            Assert.AreEqual("RaiseBoundObjectChanged", diagnostics[0].MessageId);
            Assert.IsTrue(diagnostics[0].Handled);
            Assert.AreEqual(0, secondSubscriberCalls, "The interrupted multicast dispatch does not resume.");

            attribute.Tag = later;
            Assert.AreSame(later, attribute.Tag);
            Assert.AreEqual(1, secondSubscriberCalls);
            Assert.AreEqual(1, diagnostics.Count);
            Assert.AreSame(root, attribute.Parent);
        }
        finally
        {
            Throw.BeginThrowOrAdvise -= OnDiagnostic;
            XBoundAttribute.BoundObjectChanged -= OnSecond;
            XBoundAttribute.BoundObjectChanged -= OnFirst;
        }
    }
}
