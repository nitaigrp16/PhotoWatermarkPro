#!/usr/bin/env python3
"""Validates Installer/Package/AppxManifest.xml against exact Microsoft Store identity values and required assets."""
import hashlib
import os
import sys
import xml.etree.ElementTree as ET

EXPECTED = {
    "Name": "NitaiStudio.PhotoWatermarkPro",
    "Publisher": "CN=BEDDC7D9-ACD5-4D93-AEC9-C98C64F43592",
    "PublisherDisplayName": "Nitai Studio",
    "DisplayName": "Photo Watermark Pro",
    "Version": "1.0.0.0",
    "ProcessorArchitecture": "x64",
}
EXPECTED_PFN = "NitaiStudio.PhotoWatermarkPro_pd867tecq7eyy"


def compute_pfn(name: str, publisher: str) -> str:
    alphabet = "0123456789abcdefghjkmnpqrstvwxyz"
    digest = hashlib.sha256(publisher.encode("utf-16le")).digest()[:8]
    bits = int.from_bytes(digest, "big") << 1
    pub_id = "".join(alphabet[(bits >> (i * 5)) & 0x1F] for i in range(12, -1, -1))
    return f"{name}_{pub_id}"


PKG_DIR = os.path.join(os.path.dirname(__file__), "Package")
MANIFEST_PATH = os.path.join(PKG_DIR, "AppxManifest.xml")

if not os.path.isfile(MANIFEST_PATH):
    print(f"ERROR: Missing {MANIFEST_PATH}")
    sys.exit(1)

tree = ET.parse(MANIFEST_PATH)
root = tree.getroot()
ns = {
    "f": "http://schemas.microsoft.com/appx/manifest/foundation/windows10",
    "uap": "http://schemas.microsoft.com/appx/manifest/uap/windows10",
}

identity = root.find("f:Identity", ns)
assert identity is not None, "Missing <Identity>"
for attr in ("Name", "Publisher", "Version", "ProcessorArchitecture"):
    actual = identity.attrib.get(attr)
    assert actual == EXPECTED[attr], f"Identity.{attr} mismatch: got '{actual}', expected '{EXPECTED[attr]}'"

actual_pfn = compute_pfn(identity.attrib["Name"], identity.attrib["Publisher"])
assert actual_pfn == EXPECTED_PFN, f"Calculated PFN mismatch: got '{actual_pfn}', expected '{EXPECTED_PFN}'"

props = root.find("f:Properties", ns)
assert props is not None, "Missing <Properties>"
for tag in ("DisplayName", "PublisherDisplayName"):
    el = props.find(f"f:{tag}", ns)
    assert el is not None and el.text == EXPECTED[tag], f"Properties.{tag} mismatch: got '{el.text if el is not None else None}'"

logo_paths = []
logo_el = props.find("f:Logo", ns)
if logo_el is not None and logo_el.text:
    logo_paths.append(logo_el.text)

ve = root.find(".//uap:VisualElements", ns)
assert ve is not None, "Missing <uap:VisualElements>"
for k in ("Square150x150Logo", "Square44x44Logo"):
    logo_paths.append(ve.attrib[k])

dt = ve.find("uap:DefaultTile", ns)
if dt is not None:
    for k in ("Wide310x150Logo", "Square71x71Logo", "Square310x310Logo"):
        if k in dt.attrib:
            logo_paths.append(dt.attrib[k])

sp = ve.find("uap:SplashScreen", ns)
if sp is not None and "Image" in sp.attrib:
    logo_paths.append(sp.attrib["Image"])

missing = []
for rel in logo_paths:
    norm = os.path.join(PKG_DIR, rel.replace("\\", os.sep))
    if not os.path.isfile(norm):
        missing.append(rel)

if missing:
    print(f"ERROR: Missing MSIX asset(s): {missing}")
    sys.exit(1)

print("PASS: AppxManifest.xml validated successfully!")
print(f"  Identity.Name:           {identity.attrib['Name']}")
print(f"  Identity.Publisher:      {identity.attrib['Publisher']}")
print(f"  Calculated PFN:          {actual_pfn}")
print(f"  PublisherDisplayName:    {props.find('f:PublisherDisplayName', ns).text}")
print(f"  Assets verified:         {len(logo_paths)} references exist.")
