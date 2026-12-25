# rag-mcp-system

Rails предоставляет четыре инструмента MCP по Streamable HTTP. Поиск по документации выполняет Python-сервис RAG, а правила автомобильной диагностики применяет экспертная система ES на C# из Lab5. Сервисы работают независимо. Rails передаёт исходный JSON в `content[0].text` и выставляет `isError: true` при HTTP-ошибках.

| Инструмент | HTTP | Пример аргументов |
| --- | --- | --- |
| `rag_query` | RAG · GET /find?query=… | `{"query":"Как работает StandardScaler?"}` |
| `get_facts` | ES · GET /facts | `{}` |
| `forward_inference` | ES · POST /forward | `{"facts":["engine_wont_start","starter_clicks","headlights_dim"]}` |
| `backward_inference` | ES · POST /backward | `{"facts":["engine_wont_start","starter_clicks","headlights_dim"],"goal":"battery_charge_low"}` |

Используйте идентификаторы из `get_facts`. Передавайте известные факты в каждом вызове. Прямой вывод возвращает все установленные факты, обратный — доказательство выбранной цели. В примере выше `trace` содержит правила R001 и R002. В обратном выводе `success: false` означает, что цель не доказана. Неизвестный идентификатор приводит к HTTP 400. База знаний учебная.

## Запуск

Из корня репозитория запустите [ES](ES/README.md) с .NET 10 SDK в отдельном терминале.

```powershell
dotnet run --project ES --urls http://127.0.0.1:5000
```

Проверьте [каталог фактов](http://127.0.0.1:5000/facts). ES загружает `ES/Data/facts.txt` и `ES/Data/rules.txt` при старте. Для поиска по документации отдельно запустите [RAG](RAG/README.md).

В `MCP/.env` задаются базовые адреса без путей методов. Для Rails в Docker Desktop и сервисов на хосте по умолчанию используются следующие значения.

```dotenv
ES_URL=http://host.docker.internal:5000
RAG_URL=http://host.docker.internal:8765
```

Во втором терминале из корня репозитория запустите Rails. Compose управляет только Rails.

```powershell
Set-Location MCP
docker compose up --build -d
```

- Проверка Rails — http://127.0.0.1:3000/up
- MCP по Streamable HTTP — http://127.0.0.1:3000/mcp

После изменения адресов выполните `docker compose up -d` в каталоге `MCP`. Для остановки выполните `docker compose down`. При запуске Rails напрямую на хосте вместо `host.docker.internal` используйте `127.0.0.1`.

## Проверка

Для проверки всей цепочки MCP → ES запустите ES, затем выполните в каталоге `MCP` с Ruby 4.0.1 следующие команды.

```powershell
bundle install
$env:ES_TEST_URL = "http://127.0.0.1:5000"
ruby test/mcp_test.rb
```

Без `ES_TEST_URL` интеграционный тест ES пропускается. Для проверки RAG используется локальный тестовый HTTP-сервер.
