ENV["RAILS_ENV"] = "test"
require_relative "../config/environment"
require "minitest/autorun"
require "rack/mock"
require "socket"

class McpTest < Minitest::Test
  def test_health
    assert_equal 200, Rack::MockRequest.new(Rails.application).get("/up", "HTTP_HOST" => "localhost").status
  end

  def open_session
    @client = Rack::MockRequest.new(Rails.application)
    @headers = {
      "HTTP_HOST" => "localhost",
      "CONTENT_TYPE" => "application/json",
      "HTTP_ACCEPT" => "application/json, text/event-stream"
    }
    init = post("initialize", 1, protocolVersion: "2025-11-25", capabilities: {},
                                clientInfo: { name: "test", version: "1" })
    assert_equal 200, init.status, init.body
    @headers["HTTP_MCP_SESSION_ID"] = init["mcp-session-id"]
    refute_nil @headers["HTTP_MCP_SESSION_ID"]
    assert_equal 202, post("notifications/initialized", nil).status
    tools = result(post("tools/list", 2)).fetch("tools")
    assert_equal %w[backward_inference forward_inference get_facts rag_query], tools.pluck("name").sort
  end

  def test_rag_query_over_mcp
    open_session
    query = "Тест C++ & a=b?"
    body = '[{"text": "Ответ"}, {"score": 0.1}]'
    with_rag(200, body) do
      reply = result(post("tools/call", 3, name: "rag_query", arguments: { query: query }))
      refute reply["isError"]
      assert_equal body, reply.dig("content", 0, "text")
    end
    assert_equal "GET /find?query=#{URI.encode_www_form_component(query)} HTTP/1.1", @request
    assert_equal 200, @client.delete("/mcp", @headers).status
  end

  def test_expert_system_over_mcp
    skip "Set ES_TEST_URL to a running Lab5 API" unless ENV["ES_TEST_URL"]
    previous = ENV["ES_URL"]
    begin
      ENV["ES_URL"] = ENV.fetch("ES_TEST_URL")
      open_session
      facts = %w[engine_wont_start starter_clicks headlights_dim]
      goal = "battery_charge_low"
      catalog = call_tool("get_facts").pluck("id")
      assert_empty (facts + [goal]) - catalog
      forward = call_tool("forward_inference", facts: facts)
      assert_includes forward.fetch("facts"), goal
      proof = call_tool("backward_inference", facts: facts, goal: goal)
      assert proof.fetch("success")
      assert_equal %w[R001 R002], proof.fetch("trace").pluck("rule")
      refute call_tool("backward_inference", facts: [], goal: goal).fetch("success")
      error = result(post("tools/call", 9, name: "forward_inference", arguments: { facts: ["unknown"] }))
      assert error["isError"]
      assert_equal "unknown", JSON.parse(error.dig("content", 0, "text")).fetch("id")
    ensure
      ENV["ES_URL"] = previous
      @client&.delete("/mcp", @headers)
    end
  end

  def test_rag_error
    with_rag(503, '{"detail":"busy"}') do
      response = RagQueryTool.call(query: "test")
      assert response.error?
      assert_equal '{"detail":"busy"}', response.content.first[:text]
    end
  end

  private

  def call_tool(name, arguments = {})
    reply = result(post("tools/call", name, name: name, arguments: arguments))
    refute reply["isError"], reply.inspect
    JSON.parse(reply.dig("content", 0, "text"))
  end

  def with_rag(status, body)
    previous = ENV["RAG_URL"]
    server = TCPServer.new("127.0.0.1", 0)
    ENV["RAG_URL"] = "http://127.0.0.1:#{server.addr[1]}/"
    thread = Thread.new do
      socket = server.accept
      @request = socket.gets.chomp
      while (line = socket.gets) && line != "\r\n"
      end
      socket.write("HTTP/1.1 #{status} Test\r\nContent-Type: application/json\r\nContent-Length: #{body.bytesize}\r\nConnection: close\r\n\r\n#{body}")
    ensure
      socket&.close
    end
    yield
  ensure
    ENV["RAG_URL"] = previous
    thread&.kill
    server&.close
  end

  def post(method, id, params = {})
    payload = { jsonrpc: "2.0", method: method, id: id, params: params }.compact
    @client.post("/mcp", @headers.merge(input: JSON.generate(payload)))
  end

  def result(response)
    line = response.body.lines.find { |value| value.start_with?("data:") }
    assert line, response.body
    JSON.parse(line.delete_prefix("data:")).fetch("result")
  end
end

