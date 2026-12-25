# frozen_string_literal: true

class GetFactsTool < MCP::Tool
  tool_name "get_facts"
  description "List the vehicle expert system's fact IDs and descriptions. Use these IDs for inference."
  annotations(read_only_hint: true)
  input_schema(properties: {}, additionalProperties: false)

  def self.call(**)
    JsonProxy.call("ES", "/facts")
  end
end
