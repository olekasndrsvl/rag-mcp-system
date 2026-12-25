# frozen_string_literal: true

class RagQueryTool < MCP::Tool
  tool_name "rag_query"
  description "Search the RAG documentation index and return the matching passages as JSON."
  annotations(read_only_hint: true)
  input_schema(
    properties: { query: { type: "string", minLength: 1 } },
    required: ["query"],
    additionalProperties: false
  )

  def self.call(query:)
    JsonProxy.call("RAG", "/find", params: { query: query })
  end
end
