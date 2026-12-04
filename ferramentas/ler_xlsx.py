"""Lê um .xlsx só com a biblioteca padrão e mostra as abas e as primeiras linhas de cada uma."""
import re
import sys
import zipfile
import xml.etree.ElementTree as ET

NS = {"m": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
REL = "{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id"


def col_idx(ref: str) -> int:
    letras = re.match(r"[A-Z]+", ref).group(0)
    n = 0
    for c in letras:
        n = n * 26 + (ord(c) - 64)
    return n - 1


def ler(caminho: str):
    z = zipfile.ZipFile(caminho)
    shared = []
    if "xl/sharedStrings.xml" in z.namelist():
        for si in ET.fromstring(z.read("xl/sharedStrings.xml")).findall("m:si", NS):
            shared.append("".join(t.text or "" for t in si.iter("{%s}t" % NS["m"])))
    wb = ET.fromstring(z.read("xl/workbook.xml"))
    rels = ET.fromstring(z.read("xl/_rels/workbook.xml.rels"))
    alvo = {r.get("Id"): r.get("Target") for r in rels}
    abas = []
    for s in wb.find("m:sheets", NS):
        caminho_aba = "xl/" + alvo[s.get(REL)].lstrip("/").replace("xl/", "")
        linhas = []
        for row in ET.fromstring(z.read(caminho_aba)).iter("{%s}row" % NS["m"]):
            valores = {}
            for c in row.findall("m:c", NS):
                v = c.find("m:v", NS)
                t = c.get("t")
                if t == "inlineStr":
                    texto = "".join(x.text or "" for x in c.iter("{%s}t" % NS["m"]))
                elif v is None:
                    continue
                elif t == "s":
                    texto = shared[int(v.text)]
                else:
                    texto = v.text
                valores[col_idx(c.get("r"))] = texto
            if valores:
                linha = [""] * (max(valores) + 1)
                for i, val in valores.items():
                    linha[i] = val
                linhas.append(linha)
        abas.append((s.get("name"), linhas))
    return abas


if __name__ == "__main__":
    for nome, linhas in ler(sys.argv[1]):
        print(f"=== {nome}: {len(linhas)} linhas")
        for linha in linhas[: int(sys.argv[2]) if len(sys.argv) > 2 else 12]:
            print(" | ".join(str(x).replace("\n", " ")[:28] for x in linha))
