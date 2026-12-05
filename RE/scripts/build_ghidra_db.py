#!/usr/bin/env python3
"""Build a local SQLite knowledge index from the analyzed Ghidra Joey project.

Only standard-library Python and existing Ghidra are required. Work is staged
in scratch/ and resumable. Never commit the SQLite or decompilation JSONL.
"""
from __future__ import annotations
import argparse
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
SHA256 = "db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de"
SCHEMA = """
CREATE TABLE IF NOT EXISTS metadata(key TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS functions(
 address TEXT PRIMARY KEY, name TEXT NOT NULL, size INTEGER NOT NULL,
 signature TEXT, thunk INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS refs(
 source_function TEXT NOT NULL, from_address TEXT NOT NULL,
 to_address TEXT NOT NULL, reference_type TEXT NOT NULL, target_function TEXT);
CREATE INDEX IF NOT EXISTS ix_refs_source ON refs(source_function);
CREATE INDEX IF NOT EXISTS ix_refs_target ON refs(target_function);
CREATE INDEX IF NOT EXISTS ix_refs_destination ON refs(to_address);
CREATE TABLE IF NOT EXISTS strings(address TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS pointers(address TEXT PRIMARY KEY, target_function TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS ix_pointers_target ON pointers(target_function);
CREATE TABLE IF NOT EXISTS symbols(address TEXT NOT NULL, name TEXT NOT NULL,
 PRIMARY KEY(address, name));
CREATE TABLE IF NOT EXISTS decompilations(
 address TEXT PRIMARY KEY REFERENCES functions(address),
 status TEXT NOT NULL, code TEXT, error TEXT);
CREATE TABLE IF NOT EXISTS card_callbacks(
 resource_id INTEGER PRIMARY KEY, profile TEXT NOT NULL, row_index INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS card_callback_slots(
 resource_id INTEGER NOT NULL REFERENCES card_callbacks(resource_id),
 slot TEXT NOT NULL, callback_address TEXT NOT NULL,
 PRIMARY KEY(resource_id, slot));
CREATE INDEX IF NOT EXISTS ix_card_slot_address ON card_callback_slots(callback_address);
CREATE TABLE IF NOT EXISTS card_identities(
 resource_id INTEGER NOT NULL REFERENCES card_callbacks(resource_id),
 internal_index INTEGER NOT NULL, name TEXT, class_code INTEGER,
 PRIMARY KEY(resource_id, internal_index));
"""


def open_database(path: Path) -> sqlite3.Connection:
    path.parent.mkdir(parents=True, exist_ok=True)
    db = sqlite3.connect(path)
    db.execute("PRAGMA journal_mode=WAL")
    db.execute("PRAGMA foreign_keys=ON")
    db.executescript(SCHEMA)
    return db


def records(path: Path):
    complete = False
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            row = json.loads(line)
            if row.get("kind") == "complete":
                complete = True
            yield row
    if not complete:
        raise ValueError(f"Incomplete Ghidra export: {path}")


def ingest_index(db: sqlite3.Connection, path: Path) -> int:
    stream = records(path)
    header = next(stream)
    if header.get("kind") != "meta" or header.get("executable_sha256", "").lower() != SHA256:
        raise ValueError("Unexpected Ghidra executable fingerprint")
    with db:
        for name in ("refs", "strings", "pointers", "symbols", "decompilations", "functions"):
            db.execute(f"DELETE FROM {name}")
        for row in stream:
            kind = row["kind"]
            if kind == "function":
                db.execute("INSERT INTO functions VALUES(?,?,?,?,?)", (
                    row["address"], row["name"], int(row["size"]), row.get("signature"),
                    int(row.get("thunk") == "true")))
            elif kind == "reference":
                db.execute("INSERT INTO refs VALUES(?,?,?,?,?)", (
                    row["source_function"], row["from_address"], row["to_address"],
                    row["reference_type"], row.get("target_function")))
            elif kind == "string":
                db.execute("INSERT OR REPLACE INTO strings VALUES(?,?)", (row["address"], row["value"]))
            elif kind == "function_pointer":
                db.execute("INSERT OR REPLACE INTO pointers VALUES(?,?)", (
                    row["address"], row["target_function"]))
            elif kind == "symbol":
                db.execute("INSERT OR IGNORE INTO symbols VALUES(?,?)", (row["address"], row["name"]))
        db.execute("INSERT OR REPLACE INTO metadata VALUES('executable_sha256', ?)", (SHA256,))
        db.execute("INSERT OR REPLACE INTO metadata VALUES('index_imported', 'yes')")
    return db.execute("SELECT COUNT(*) FROM functions").fetchone()[0]


def ingest_card_callbacks(db: sqlite3.Connection, catalog: Path) -> int:
    """Load the existing, versioned callback catalog (no DAT/EXE needed)."""
    doc = json.loads(catalog.read_text(encoding="utf-8"))
    if doc.get("target_sha256", "").lower() != SHA256:
        raise ValueError("Unexpected callback catalog executable fingerprint")
    profiles = {row["id"]: row["callbacks"] for row in doc["profiles"]}
    slots = doc["slot_order"]
    with db:
        db.execute("DELETE FROM card_identities")
        db.execute("DELETE FROM card_callback_slots")
        db.execute("DELETE FROM card_callbacks")
        for record in doc["records"]:
            resource_id, profile = record["resource_id"], record["profile"]
            db.execute("INSERT INTO card_callbacks VALUES(?,?,?)", (
                resource_id, profile, record["row"]))
            for slot, address in zip(slots, profiles[profile]):
                if address:
                    normalized = f"{int(address, 16):08X}"
                    db.execute("INSERT INTO card_callback_slots VALUES(?,?,?)", (
                        resource_id, slot, normalized))
            for identity in record.get("identities", []):
                db.execute("INSERT INTO card_identities VALUES(?,?,?,?)", (
                    resource_id, identity["index"], identity.get("name"),
                    identity.get("class_code")))
    return db.execute("SELECT COUNT(*) FROM card_callbacks").fetchone()[0]


def ingest_decompilation(db: sqlite3.Connection, path: Path) -> int:
    decompiled = [row for row in records(path) if row.get("kind") == "decompilation"]
    with db:
        db.executemany("INSERT OR REPLACE INTO decompilations VALUES(?,?,?,?)", [
            (row["address"], row["status"], row.get("code"), row.get("error"))
            for row in decompiled
        ])
    return len(decompiled)


def run_headless(ghidra: Path, stage: Path, name: str, mode: str,
                 parameters: list[str], wall_timeout: int, force: bool = False) -> Path:
    output = stage / f"{name}.jsonl"
    if not force and output.is_file() and any(row.get("kind") == "complete" for row in records(output)):
        return output
    partial = stage / f"{name}.partial.jsonl"
    partial.unlink(missing_ok=True)
    with tempfile.TemporaryDirectory(dir=stage, prefix="headless-") as scratch:
        scratch_path = Path(scratch)
        env = os.environ.copy()
        env["XDG_CONFIG_HOME"] = str(scratch_path / "config")
        env["GHIDRA_HEADLESS_JAVA_OPTIONS"] = (
            "-Dapplication.settingsdir=" + str(scratch_path / "settings") +
            " -Dapplication.cachedir=" + str(scratch_path / "cache"))
        command = [
            str(ghidra / "support" / "analyzeHeadless"), str(ROOT.parent / "ghidra-projects"),
            "Joey", "-process", "joey_pc.exe", "-noanalysis", "-readOnly",
            "-scriptPath", str(ROOT / "scripts"), "-postScript", "ExportJoeyKnowledge.java",
            str(partial), mode, *parameters, "-log", str(stage / f"{name}.ghidra.log")
        ]
        try:
            with (stage / f"{name}.console.log").open("w", encoding="utf-8") as logfile:
                status = subprocess.run(command, cwd=ROOT, env=env, stdout=logfile,
                                        stderr=subprocess.STDOUT, timeout=wall_timeout).returncode
        except subprocess.TimeoutExpired as exc:
            raise RuntimeError(f"{name} exceeded {wall_timeout}s; see logs in {stage}") from exc
    if status != 0:
        raise RuntimeError(f"Ghidra export {name} failed (exit {status}); see {stage}/{name}.console.log")
    # Consume the generator to ensure JSON syntax and completion marker.
    # Stream the result to avoid materializing a large all-function index.
    final = None
    for row in records(partial):
        final = row
    if final is None or final.get("kind") != "complete":
        raise RuntimeError(f"Ghidra output {name} is incomplete")
    partial.replace(output)
    return output


def build(args) -> int:
    stage = (ROOT / args.stage).resolve()
    output = (ROOT / args.output).resolve()
    stage.mkdir(parents=True, exist_ok=True)
    ghidra = Path(os.environ.get("GHIDRA_INSTALL_DIR", str(ROOT.parents[1] / "tools/ghidra_12.2_PUBLIC")))
    if not (ghidra / "support" / "analyzeHeadless").exists():
        raise FileNotFoundError(f"Ghidra headless not found: {ghidra} (set GHIDRA_INSTALL_DIR)")
    if not (ROOT.parent / "ghidra-projects").is_dir():
        raise FileNotFoundError("Missing Ghidra project folder: ghidra-projects")
    with open_database(output) as db:
        already_indexed = db.execute("SELECT value FROM metadata WHERE key='index_imported'").fetchone()
        if not already_indexed or args.reindex:
            print("[1/2] Exporting complete function/reference/string index", flush=True)
            index_path = run_headless(ghidra, stage, "index", "index", [], args.index_timeout, force=args.reindex)
            n = ingest_index(db, index_path)
        else:
            n = db.execute("SELECT COUNT(*) FROM functions").fetchone()[0]
            print("[1/2] Reusing existing index", flush=True)
        print(f"Functions indexed: {n}", flush=True)
        catalog = ROOT / "docs/evidence/card-callback-catalog.json"
        if catalog.is_file():
            ncards = ingest_card_callbacks(db, catalog)
            print(f"Indexed card callback records: {ncards}", flush=True)
        if args.index_only:
            print(f"SQLite created: {output}", flush=True)
            return 0
        all_addresses = [row[0] for row in db.execute("SELECT address FROM functions ORDER BY address")]
        max_functions = min(len(all_addresses), args.max_functions or len(all_addresses))
        for start in range(0, max_functions, args.batch_size):
            end = min(start + args.batch_size, max_functions)
            group = all_addresses[start:end]
            done = db.execute("SELECT address FROM decompilations WHERE address IN (" +
                ",".join("?" for _ in group) + ")" +
                (" AND status='ok'" if args.retry_errors else ""), group).fetchall()
            if len(done) == len(group):
                continue
            name = f"decompile-{start:06d}-{end:06d}"
            print(f"[2/2] Decompiling functions {start+1}..{end} / {max_functions}", flush=True)
            batch = run_headless(ghidra, stage, name, "decompile",
                                 [str(start), str(end-start), str(args.timeout_per_function)],
                                 (end-start) * (args.timeout_per_function+4) + 180,
                                 force=args.retry_errors)
            n_ingested = ingest_decompilation(db, batch)
            print(f"Imported {n_ingested} decompilations", flush=True)
        success, failed = db.execute("SELECT SUM(status='ok'), SUM(status!='ok') FROM decompilations").fetchone()
        db.execute("PRAGMA wal_checkpoint(TRUNCATE)")
        print(f"SQLite: {output} | index: {len(all_addresses)} | decompiled: {success or 0} | failures: {failed or 0}")
    return 0


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=Path("scratch/joey-knowledge.sqlite"))
    parser.add_argument("--stage", type=Path, default=Path("scratch/ghidra-knowledge-export"))
    parser.add_argument("--index-only", action="store_true")
    parser.add_argument("--reindex", action="store_true")
    parser.add_argument("--retry-errors", action="store_true")
    parser.add_argument("--max-functions", type=int, default=None)
    parser.add_argument("--batch-size", type=int, default=100)
    parser.add_argument("--timeout-per-function", type=int, default=15)
    parser.add_argument("--index-timeout", type=int, default=3600)
    args = parser.parse_args(argv)
    if args.max_functions is not None and args.max_functions < 1:
        parser.error("--max-functions must be positive")
    if not 1 <= args.batch_size <= 500 or not 1 <= args.timeout_per_function <= 300:
        parser.error("--batch-size must be in 1..500 and timeout in 1..300")
    try:
        return build(args)
    except (RuntimeError, ValueError, OSError, sqlite3.Error) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
