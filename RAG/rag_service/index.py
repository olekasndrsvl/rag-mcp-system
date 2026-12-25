import re
from pathlib import Path

import joblib
import numpy as np
import snowballstemmer
from rank_bm25 import BM25Okapi

from .corpus import DEFAULT_CORPUS, load_corpus

CHUNK_SIZE = 100
CHUNK_OVERLAP = 20
TOP_K = 5
RRF_K = 60
CANDIDATES = 50
DENSE_WEIGHT = 1.0
LEXICAL_WEIGHT = 0.3
SCHEMA_VERSION = 5
EMBED_MODEL = "intfloat/multilingual-e5-small"
QUERY_PREFIX = "query: "
PASSAGE_PREFIX = "passage: "
DEFAULT_CACHE = Path(__file__).resolve().parent.parent / ".cache" / "index-rag_corpus.joblib"

_TOKEN = re.compile(r"(?u)\b\w+\b")
_STEMMER = snowballstemmer.stemmer("russian")
_MODELS = {}


def tokenize(text):
    words = _TOKEN.findall(text.lower().replace("\\_", "_"))
    return _STEMMER.stemWords(words)


def load_model(model_name=EMBED_MODEL):
    model = _MODELS.get(model_name)
    if model is None:
        from sentence_transformers import SentenceTransformer

        model = SentenceTransformer(model_name)
        _MODELS[model_name] = model
    return model


def encode_passages(texts, model_name=EMBED_MODEL):
    vectors = load_model(model_name).encode(
        [f"{PASSAGE_PREFIX}{text}" for text in texts],
        batch_size=32,
        normalize_embeddings=True,
        show_progress_bar=False,
    )
    return np.asarray(vectors, dtype="float32")


def encode_query(query, model_name=EMBED_MODEL):
    vector = load_model(model_name).encode(
        [f"{QUERY_PREFIX}{query}"],
        normalize_embeddings=True,
        show_progress_bar=False,
    )[0]
    return np.asarray(vector, dtype="float32")


def chunk_words(text, size=CHUNK_SIZE, overlap=CHUNK_OVERLAP):
    words = text.split()
    if len(words) <= size:
        return [" ".join(words)]
    step = size - overlap
    starts = [*range(0, len(words) - size, step), len(words) - size]
    return [" ".join(words[start : start + size]) for start in starts]


def corpus_key(corpus_path):
    path = Path(corpus_path)
    stat = path.stat()
    return f"{path.name}:{stat.st_size}:{int(stat.st_mtime)}"


def build_index(corpus_path=DEFAULT_CORPUS, cache_path=DEFAULT_CACHE):
    docs = load_corpus(corpus_path)
    indexed, metas = [], []
    for doc in docs:
        parts = chunk_words(doc["content"])
        for i, part in enumerate(parts):
            indexed.append(f"{doc['title']}\n{part}")
            metas.append(
                {
                    "chunk_id": f"{doc['doc_id']}#{i:04d}",
                    "doc_id": doc["doc_id"],
                    "title": doc["title"],
                    "source": doc["source"],
                    "text": part,
                }
            )
    payload = {
        "schema": SCHEMA_VERSION,
        "corpus": corpus_key(corpus_path),
        "docs": len(docs),
        "chunks": len(metas),
        "model_name": EMBED_MODEL,
        "tokens": [tokenize(text) for text in indexed],
        "embeddings": encode_passages(indexed),
        "metas": metas,
    }
    cache_path = Path(cache_path)
    cache_path.parent.mkdir(parents=True, exist_ok=True)
    joblib.dump(payload, cache_path)
    return payload


class RagIndex:
    def __init__(self, payload):
        self.chunk_count = payload["chunks"]
        self.model_name = payload["model_name"]
        self.tokens = payload["tokens"]
        self.embeddings = payload["embeddings"]
        self.metas = payload["metas"]
        self._bm25 = None

    @classmethod
    def load(cls, cache_path=DEFAULT_CACHE, corpus_path=DEFAULT_CORPUS):
        cache_path = Path(cache_path)
        payload = joblib.load(cache_path) if cache_path.exists() else None
        if not cls._is_fresh(payload, corpus_path):
            payload = build_index(corpus_path, cache_path)
        return cls(payload)

    @staticmethod
    def _is_fresh(payload, corpus_path):
        if payload is None:
            return False
        return (
            payload.get("schema") == SCHEMA_VERSION
            and payload.get("model_name") == EMBED_MODEL
            and payload.get("corpus") == corpus_key(corpus_path)
        )

    @property
    def model(self):
        return load_model(self.model_name)

    @property
    def bm25(self):
        if self._bm25 is None:
            self._bm25 = BM25Okapi(self.tokens)
        return self._bm25

    def _scores(self, query):
        tokens = tokenize(query)
        lexical = np.asarray(
            self.bm25.get_scores(tokens) if tokens else np.zeros(self.chunk_count), dtype="float64"
        )
        dense = self.embeddings @ encode_query(query, self.model_name)
        return lexical, dense

    def find(self, query, top_k=TOP_K):
        lexical, dense = self._scores(query)
        fused = {}
        # RRF с весами: dense — основной сигнал, BM25 — вспомогательный
        # (веса подобраны на dev-наборе запросов: dense 1.0 : BM25 0.3).
        for scores, weight in ((lexical, LEXICAL_WEIGHT), (dense, DENSE_WEIGHT)):
            ranked = [int(i) for i in np.argsort(-scores, kind="stable")[:CANDIDATES] if scores[i] > 0]
            for rank, idx in enumerate(ranked, start=1):
                fused[idx] = fused.get(idx, 0.0) + weight / (RRF_K + rank)
        return [self.metas[idx] for idx in sorted(fused, key=fused.get, reverse=True)[:top_k]]
