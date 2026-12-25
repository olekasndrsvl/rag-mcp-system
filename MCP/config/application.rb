# frozen_string_literal: true

require_relative "boot"

require "rails"
require "action_controller/railtie"

require "mcp"
require "dotenv"

Dotenv.load(File.expand_path("../.env", __dir__))

module RagMcp
  class Application < Rails::Application
    config.load_defaults(8.1)
    config.api_only = true
    config.i18n.available_locales = %i[ru en]
    config.i18n.default_locale = ENV.fetch("APP_LOCALE", "ru").to_sym
    config.i18n.fallbacks = [:en]
    config.enable_reloading = false
    config.eager_load = true

    config.logger = ActiveSupport::Logger.new($stdout)
  end
end
