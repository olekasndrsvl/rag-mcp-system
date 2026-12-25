import json
from pathlib import Path

DEFAULT_CORPUS = Path(__file__).resolve().parent.parent / "rag_corpus.json"
REQUIRED_FIELDS = ("doc_id", "title", "source_url", "text")


def load_corpus(path=DEFAULT_CORPUS):
    path = Path(path)
    rows = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(rows, list):
        raise ValueError(f"{path}: ожидается JSON-массив документов")
    docs = []
    for i, row in enumerate(rows):
        missing = [field for field in REQUIRED_FIELDS if field not in row]
        if missing:
            raise ValueError(f"{path}: документ #{i} без полей {missing}")
        docs.append(
            {
                "doc_id": row["doc_id"],
                "title": row["title"],
                "source": row["source_url"],
                "content": row["text"],
            }
        )
    return docs

