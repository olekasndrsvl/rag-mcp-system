# frozen_string_literal: true

require "net/http"

class JsonProxy
  DEFAULTS = { "ES" => "http://127.0.0.1:5000", "RAG" => "http://127.0.0.1:8765" }.freeze

  def self.call(service, path, params: nil, payload: nil)
    base = ENV.fetch("#{service}_URL", DEFAULTS.fetch(service))
    uri = URI.parse("#{base.delete_suffix('/')}#{path}")
    return failure("Invalid #{service}_URL") unless uri.is_a?(URI::HTTP) && uri.host

    uri.query = URI.encode_www_form(params) if params
    http = Net::HTTP.new(uri.host, uri.port)
    http.use_ssl = uri.scheme == "https"
    http.open_timeout = 5
    http.read_timeout = 30
    http.max_retries = 0

    request = payload ? Net::HTTP::Post.new(uri) : Net::HTTP::Get.new(uri)
    request["Accept"] = "application/json"
    if payload
      request["Content-Type"] = "application/json"
      request.body = JSON.generate(payload)
    end
    response = http.request(request)
    body = response.body.to_s.force_encoding(Encoding::UTF_8)
    JSON.parse(body)
    MCP::Tool::Response.new([{ type: "text", text: body }], error: !response.is_a?(Net::HTTPSuccess))
  rescue URI::InvalidURIError
    failure("Invalid #{service}_URL")
  rescue JSON::ParserError
    failure("#{service} returned invalid JSON (HTTP #{response.code})")
  rescue Timeout::Error, SocketError, SystemCallError, IOError, Net::ProtocolError, OpenSSL::SSL::SSLError
    failure("#{service} server unavailable")
  end

  def self.failure(message)
    MCP::Tool::Response.new([{ type: "text", text: message }], error: true)
  end
end
