"""Repeat prebuilt serializer probes in fresh processes, alternating order by round."""

import csv
import os
from pathlib import Path
import re
import subprocess
import sys
import time


def run(executable, *args):
    """Time one launch through exit and return the validated child's output."""
    start = time.perf_counter_ns()
    result = subprocess.run([executable, *args], stdout=subprocess.PIPE, check=True)
    elapsed = time.perf_counter_ns() - start
    return elapsed, result.stdout.decode("utf-8").splitlines()


def measure(output, rounds):
    """Record startup, generated pairs and single-direction book operations."""
    name = "FastXml.AotSmoke" + (".exe" if os.name == "nt" else "")
    profiles = [("JIT", output / "jit" / name), ("Native AOT", output / "aot" / name)]
    cases = [(path, direction) for path in ("framework", "static", "runtime")
             for direction in ("read", "write")]
    probe = Path("benchmarks/FastXml.Benchmarks/bin/Release/net10.0/FastXml.Benchmarks.dll")
    with (output / "probes.csv").open("x", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["Round", "Path", "Phase", "Model", "Operation", "NsPerOp", "BytesPerOp"])
        for index in range(1, rounds + 1):
            for profile, executable in profiles:
                flags = ["--require-native"] if profile == "Native AOT" else []
                elapsed, lines = run(executable, "--startup", *flags)
                if lines:
                    raise ValueError("Unexpected startup output")
                writer.writerow([index, profile, "Startup", "", "launch", elapsed, ""])
                for phase, extra in (("Warm", []), ("Extended", ["--extended"])):
                    _, lines = run(executable, "--benchmark", *flags, *extra)
                    if len(lines) != 3 or not lines[0].endswith("passed."):
                        raise ValueError("Missing smoke results")
                    for model, line in zip(("Book", "BookShelf"), lines[1:]):
                        match = re.fullmatch(
                            rf"{profile} generated {model} XML, 100000 pairs, "
                            r"(\d+[.,]\d+) ns/pair, (\d+[.,]\d+) managed bytes/pair\.", line)
                        if not match:
                            raise ValueError(line)
                        writer.writerow([index, profile, phase, model, "pair",
                                         *(value.replace(",", ".") for value in match.groups())])
            for path, direction in cases:
                _, lines = run("dotnet", probe, "--" + path, direction)
                if len(lines) != 3:
                    raise ValueError("Incomplete book measurements")
                for phase, line in zip(("First", "Warmup", "Warm"), lines):
                    match = re.fullmatch(rf"{phase} {direction} (\d+) ns/op, (\d+) B/op", line)
                    if not match:
                        raise ValueError(line)
                    writer.writerow([index, path, phase, "Book", direction, *match.groups()])
            stream.flush()
            profiles.reverse()
            cases.reverse()
            print(f"Completed round {index} of {rounds}", flush=True)


if __name__ == "__main__":
    measure(Path(sys.argv[1]).resolve(), int(sys.argv[2]))
