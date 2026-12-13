#!/usr/bin/env python3
"""Ferramenta auxiliar: gera MANIFEST_SHA256.txt de uma pasta.

Uso: python tools/python/manifest.py <pasta>
Nao e dependencia do App; serve para evidencia de build/teste.
"""
import hashlib
import sys
from pathlib import Path


def main() -> int:
    if len(sys.argv) != 2:
        print("Uso: manifest.py <pasta>", file=sys.stderr)
        return 2
    root = Path(sys.argv[1])
    if not root.is_dir():
        print(f"Pasta nao existe: {root}", file=sys.stderr)
        return 2
    lines = []
    for path in sorted(p for p in root.rglob("*") if p.is_file()):
        if path.name == "MANIFEST_SHA256.txt":
            continue
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        lines.append(f"{digest}  {path.relative_to(root).as_posix()}")
    out = root / "MANIFEST_SHA256.txt"
    out.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"{len(lines)} arquivos -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
