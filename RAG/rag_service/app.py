from contextlib import asynccontextmanager

import uvicorn
from fastapi import FastAPI, Query

from .index import RagIndex

state = {}


@asynccontextmanager
async def lifespan(_app):
    index = RagIndex.load()
    index.model  # прогреваем модель эмбеддингов до первого запроса
    state["index"] = index
    yield
    state.clear()


app = FastAPI(title="rag-docs", lifespan=lifespan)


@app.get("/find")
def find(query: str = Query(min_length=1)):
    return state["index"].find(query)


if __name__ == "__main__":
    uvicorn.run(app, host="127.0.0.1", port=8765)
