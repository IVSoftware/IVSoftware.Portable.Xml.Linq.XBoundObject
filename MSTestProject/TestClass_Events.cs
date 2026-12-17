using IVSoftware.Portable.Common.Exceptions;
using IVSoftware.Portable.Disposable;
using IVSoftware.Portable.Xml.Linq;
using IVSoftware.Portable.Xml.Linq.XBoundObject;
using IVSoftware.WinOS.MSTest.Extensions;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using System.Xml.Linq;

namespace XBoundObject.MSTest;

[TestClass]
public class TestClass_Events
{
    [TestMethod]
    public void TestMethod_RaiseEvents()
    {
        string actual, expected;

        int
            countOB = 0,
            countBOC = 0,
            countThrow = 0;
        #region L o c a l F x		
        using var local = this.WithOnDispose(
            onInit: (sender, e) =>
            {
                Throw.BeginThrowOrAdvise += localOnBeginThrowOrAdvise;
                XBoundAttribute.ObjectBound += localOnObjectBound;
                XBoundAttribute.BoundObjectChanged += localOnBoundObjectChanged;
            },
            onDispose: (sender, e) =>
            {
                XBoundAttribute.BoundObjectChanged -= localOnBoundObjectChanged;
                XBoundAttribute.ObjectBound -= localOnObjectBound;
                Throw.BeginThrowOrAdvise -= localOnBeginThrowOrAdvise;
            });

        void localOnObjectBound(object? sender, ObjectBoundEventArgs e)
        {
            countOB++;
        }
        void localOnBoundObjectChanged(object? sender, ObjectBoundEventArgs e)
        {
            countBOC++;
            if(sender is XBoundAttribute xba)
            {
                Assert.IsInstanceOfType<TestItem>(e.BoundObject);
                xba.Tag = 1;
                Assert.IsInstanceOfType<TestItem>(xba.Tag);
            }
        }
        void localOnBeginThrowOrAdvise(object? sender, Throw e)
        {
            countThrow++;
            e.Handled = true;
        }
        #endregion L o c a l F x


        localClearCounts();
        var xba = new XBoundAttribute("xba", new TestItem());
        actual = localCounts();
        actual.ToClipboardExpected();
        { }
        expected = @" 
0,1,1";

        Assert.AreEqual(
            expected.NormalizeResult(),
            actual.NormalizeResult(),
            "Expecting reentrancy prevented: 1 tag change + one remedial exception."
        );

        localClearCounts();
        var xel = new XElement("xel").WithBoundAttributeValue(new TestItem());

        actual = localCounts();
        actual.ToClipboardExpected();
        { }
        expected = @" 
1,1,1"
        ;

        Assert.AreEqual(
            expected.NormalizeResult(),
            actual.NormalizeResult(),
            "Expecting reentrancy prevented: 1 binding change + 1 tag change + one remedial exception."
        );

        #region L o c a l F x
        string localCounts() => $"{countOB},{countBOC},{countThrow}";
        void localClearCounts() => countOB = countBOC = countThrow = 0;
        #endregion L o c a l F x
    }    

    class TestItem { }
}
