from rag_service.index import DEFAULT_CACHE, EMBED_MODEL, build_index


def main():
    payload = build_index()
    embeddings = payload["embeddings"]
    print(
        f"docs={payload['docs']} chunks={payload['chunks']} dim={embeddings.shape[1]} "
        f"embeddings={embeddings.shape} model={EMBED_MODEL} cache={DEFAULT_CACHE}"
    )


if __name__ == "__main__":
    main()
