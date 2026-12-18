"""Merges the TRX files of a run made in passes into the first one (results, definitions, entries, counters, times).
Usage: python Tools/Local/merge_trx.py <target.trx> <other.trx> [...]   (the other files are deleted)
"""
import os
import sys
import xml.etree.ElementTree as ET

NS = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
ET.register_namespace("", NS)


def q(tag):
    return f"{{{NS}}}{tag}"


target_path, others = sys.argv[1], sys.argv[2:]
tree = ET.parse(target_path)
root = tree.getroot()
for path in others:
    other = ET.parse(path).getroot()
    for section in ("Results", "TestDefinitions", "TestEntries"):
        into, add = root.find(q(section)), other.find(q(section))
        if add is None:
            continue
        if into is None:
            into = ET.SubElement(root, q(section))
        into.extend(list(add))
    counters, add = root.find(f"{q('ResultSummary')}/{q('Counters')}"), other.find(f"{q('ResultSummary')}/{q('Counters')}")
    if counters is not None and add is not None:
        for key, value in add.attrib.items():
            if value.isdigit():
                counters.set(key, str(int(counters.get(key, "0")) + int(value)))
    times, add = root.find(q("Times")), other.find(q("Times"))
    if times is not None and add is not None:
        for key, pick in (("start", min), ("queuing", min), ("creation", min), ("finish", max)):
            if times.get(key) and add.get(key):
                times.set(key, pick(times.get(key), add.get(key)))
    summary = root.find(q("ResultSummary"))
    if summary is not None and other.find(q("ResultSummary")) is not None and other.find(q("ResultSummary")).get("outcome") == "Failed":
        summary.set("outcome", "Failed")
tree.write(target_path, encoding="utf-8", xml_declaration=True)
for path in others:
    os.remove(path)
print(f"merged {len(others)} pass result file(s) into {target_path}")
