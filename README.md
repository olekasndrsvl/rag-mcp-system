# rag-mcp-system

В `MCP/` находится шаблон Rails 8.1 API с MCP Ruby SDK без базы данных и зарегистрированных инструментов.
Папка `RAG/` пока пустая.

## Запуск

```powershell
Set-Location MCP
docker compose up --build -d
```

- Проверка Rails — http://127.0.0.1:3000/up
- MCP по Streamable HTTP — http://127.0.0.1:3000/mcp

Для остановки выполните `docker compose down` в каталоге `MCP`.
Локальные тесты с Ruby 4.0.1 можно запустить там же командами `bundle install` и `ruby test/mcp_test.rb`.
