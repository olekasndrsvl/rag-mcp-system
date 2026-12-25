# frozen_string_literal: true

class ForwardInferenceTool < MCP::Tool
  tool_name "forward_inference"
  description "Derive vehicle diagnostic facts and rule explanations from known fact IDs returned by get_facts."
  annotations(read_only_hint: true)
  input_schema(
    properties: { facts: { type: "array", items: { type: "string", minLength: 1 } } },
    required: ["facts"],
    additionalProperties: false
  )

  def self.call(facts:)
    JsonProxy.call("ES", "/forward", payload: { facts: facts })
  end
end
