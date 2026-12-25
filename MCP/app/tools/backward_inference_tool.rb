# frozen_string_literal: true

class BackwardInferenceTool < MCP::Tool
  tool_name "backward_inference"
  description "Check whether known vehicle facts prove a goal. Use IDs from get_facts. Failure to prove does not disprove the goal."
  annotations(read_only_hint: true)
  input_schema(
    properties: {
      facts: { type: "array", items: { type: "string", minLength: 1 } },
      goal: { type: "string", minLength: 1 }
    },
    required: %w[facts goal],
    additionalProperties: false
  )

  def self.call(facts:, goal:)
    JsonProxy.call("ES", "/backward", payload: { facts: facts, goal: goal })
  end
end
