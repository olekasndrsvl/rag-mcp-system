server = MCP::Server.new(
  name: "rag_mcp",
  title: "RAG MCP Server",
  version: "0.1.0",
  tools: [RagQueryTool, GetFactsTool, ForwardInferenceTool, BackwardInferenceTool]
)
transport = MCP::Server::Transports::StreamableHTTPTransport.new(server)

Rails.application.routes.draw do
  mount transport => "/mcp"
  get "/up", to: "rails/health#show"
end
