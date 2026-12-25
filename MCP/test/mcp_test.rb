ENV["RAILS_ENV"] = "test"
require_relative "../config/environment"
require "minitest/autorun"
require "rack/mock"

class McpTest < Minitest::Test
  def test_health
    assert_equal 200, Rack::MockRequest.new(Rails.application).get("/up", "HTTP_HOST" => "localhost").status
  end

  def test_empty_mcp_server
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
    assert_empty tools
    assert_equal 200, @client.delete("/mcp", @headers).status
  end

  private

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

