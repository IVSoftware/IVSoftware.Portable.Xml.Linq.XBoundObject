"""Inspect the local release candidate without installing it into a package store."""

from pathlib import Path
from zipfile import ZipFile
import hashlib
import json
import xml.etree.ElementTree as ET


evidence = Path(__file__).resolve().parent
root = evidence.parents[1]
package = root / (
    "IVSoftware.Portable.Xml.Linq.XBoundObject/bin/Release/"
    "IVSoftware.Portable.Xml.Linq.XBoundObject.2.1.3-beta.0.nupkg"
)
namespace = {"n": "http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"}

with ZipFile(package) as archive:
    files = archive.namelist()
    metadata = ET.fromstring(
        archive.read("IVSoftware.Portable.Xml.Linq.XBoundObject.nuspec")
    ).find("n:metadata", namespace)

    def field(name):
        return metadata.find("n:" + name, namespace).text

    assert field("id") == "IVSoftware.Portable.Xml.Linq.XBoundObject"
    assert field("version") == "2.1.3-beta.0"
    assert field("authors") == "Thomas C. Gregor"
    assert field("license") == "MIT"
    assert field("readme") == "README.md"
    assert field("icon") == "ivs-nuget-logo.8.png"
    assert field("requireLicenseAcceptance").lower() == "true"
    notes = field("releaseNotes")
    assert notes.lstrip().startswith("2.1.3-beta.0")
    assert "BoundObjectChanged" in notes
    assert "per-attribute notification guards" in notes
    assert "ObjectBound retains its parent XElement sender and XBoundAttribute payload" in notes
    assert "Restored silent XBoundAttribute.Tag assignment" not in notes
    dependencies = {
        dependency.attrib["id"]: dependency.attrib["version"]
        for dependency in metadata.findall("n:dependencies/n:group/n:dependency", namespace)
    }
    assert dependencies == {
        "IVSoftware.Portable.Common": "1.1.2",
        "IVSoftware.Portable.Disposable": "2.0.0",
        "IVSoftware.Portable.Threading": "2.0.0",
        "IVSoftware.Portable.WatchdogTimer": "2.0.0-rc",
    }
    libraries = [name for name in files if name.startswith("lib/")]
    assert libraries == [
        "lib/netstandard2.0/IVSoftware.Portable.Xml.Linq.XBoundObject.dll"
    ]
    assembly = archive.read(libraries[0])
    output = root / (
        "IVSoftware.Portable.Xml.Linq.XBoundObject/bin/Release/netstandard2.0/"
        "IVSoftware.Portable.Xml.Linq.XBoundObject.dll"
    )
    assert assembly == output.read_bytes()
    assert archive.read("README.md") == (root / "README.md").read_bytes()
    assert "README/XBoundClickableObjects.md" in files
    assert not any(
        name.lower().endswith((".pfx", ".snk", ".key"))
        or "/test" in name.lower()
        or name.startswith("src/")
        for name in files
    )

inspection = {
    "passed": True,
    "package": str(package),
    "sha256": hashlib.sha256(package.read_bytes()).hexdigest(),
    "assemblySha256": hashlib.sha256(assembly).hexdigest(),
    "id": field("id"),
    "version": field("version"),
    "authors": field("authors"),
    "dependencies": dependencies,
    "files": files,
    "publication": "Corrected local candidate; no feed installation or publication.",
}
(evidence / "package-inspection.json").write_text(
    json.dumps(inspection, indent=2), encoding="utf-8"
)
print(json.dumps(inspection, indent=2))
