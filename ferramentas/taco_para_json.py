"""Converte a aba principal da TACO (4ª ed., NEPA/UNICAMP) num JSON enxuto para o Fôlego.

Uso: python -I taco_para_json.py <taco.xlsx> <saida.json>
Valores: "*" (não analisado) e vazio viram null; "NA" (não se aplica) e "Tr" (traço) viram 0.
"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from ler_xlsx import ler  # noqa: E402

COLUNAS = {
    "kcal": 3,
    "proteinaG": 5,
    "gorduraG": 6,
    "colesterolMg": 7,
    "carboidratoG": 8,
    "fibraG": 9,
    "calcioMg": 11,
    "magnesioMg": 12,
    "ferroMg": 16,
    "sodioMg": 17,
    "potassioMg": 18,
    "zincoMg": 20,
    "vitaminaCMg": 28,
}


def numero(texto):
    if texto is None:
        return None
    t = str(texto).strip()
    if t in ("", "*", "-"):
        return None
    # NA = não se aplica (o nutriente não existe no alimento) e Tr = traço: os dois contam como 0.
    if t == "NA" or t.lower() == "tr":
        return 0.0
    try:
        return round(float(t.replace(",", ".")), 2)
    except ValueError:
        return None


def main(origem, destino):
    abas = ler(origem)
    nome_aba, linhas = abas[0]
    alimentos = []
    grupo = None
    for linha in linhas:
        primeira = str(linha[0]).strip() if linha else ""
        descricao = str(linha[1]).strip() if len(linha) > 1 else ""
        # Linha de grupo: só a primeira coluna preenchida, com texto.
        if primeira and not primeira.replace(".", "").isdigit() and not any(str(x).strip() for x in linha[1:]):
            grupo = primeira
            continue
        if not primeira.replace(".", "").isdigit() or not descricao:
            continue
        item = {"id": int(float(primeira)), "nome": " ".join(descricao.split()), "grupo": grupo}
        for campo, coluna in COLUNAS.items():
            item[campo] = numero(linha[coluna]) if coluna < len(linha) else None
        alimentos.append(item)

    ids = [a["id"] for a in alimentos]
    assert len(ids) == len(set(ids)), "ids repetidos"
    saida = {
        "fonte": "TACO - Tabela Brasileira de Composição de Alimentos, 4ª edição revisada e ampliada. "
        "NEPA/UNICAMP, Campinas, 2011. Valores por 100 g de parte comestível.",
        "aba": nome_aba,
        "alimentos": alimentos,
    }
    Path(destino).write_text(json.dumps(saida, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")

    grupos = {}
    for a in alimentos:
        grupos[a["grupo"]] = grupos.get(a["grupo"], 0) + 1
    print(f"{len(alimentos)} alimentos, ids {min(ids)}-{max(ids)}")
    for g, n in grupos.items():
        print(f"  {n:4d}  {g}")
    sem_kcal = [a["nome"] for a in alimentos if a["kcal"] is None]
    print("sem kcal:", len(sem_kcal), sem_kcal[:5])
    for a in alimentos[:2] + alimentos[-2:]:
        print(a)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
