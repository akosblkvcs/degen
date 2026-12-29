.PHONY: check lint lint-api lint-marketdata lint-web types types-api types-marketdata \
	types-web test fmt install dev api marketdata web image psql db-reset

# Everything CI checks
check: lint types test

# Formatting and lint rules, one target per part
lint: lint-api lint-marketdata lint-web

# C# formatting
lint-api:
	cd api && dotnet csharpier check .

# Python formatting and lint rules
lint-marketdata:
	cd marketdata && uv run ruff format --check . && uv run ruff check .

# TypeScript formatting and lint rules
lint-web:
	cd web && pnpm exec prettier --check . && pnpm exec eslint .

# Types, strict, one target per part
types: types-api types-marketdata types-web

# C# types and analyzers, through the build
types-api:
	cd api && dotnet build

# Python types
types-marketdata:
	cd marketdata && uv run mypy .

# TypeScript types, templates included
types-web:
	cd web && pnpm exec ngc --project tsconfig.app.json --noEmit

# Tests
test:
	cd web && pnpm test --watch=false

# Format, and fix what lints
fmt:
	cd api && dotnet csharpier format .
	cd marketdata && uv run ruff format . && uv run ruff check --fix .
	cd web && pnpm exec prettier --write . && pnpm exec eslint --fix .

# Install the locked dependencies
install:
	cd api && dotnet tool restore && dotnet restore --locked-mode
	cd marketdata && uv sync --locked
	cd web && pnpm install --frozen-lockfile

# The whole dev stack, through process-compose
dev: install
	process-compose up

# The API alone
api:
	cd api && dotnet watch --project src/Degen.Api

# The market data service alone
marketdata:
	cd marketdata && uv run uvicorn main:app --host 127.0.0.1 --port 5030 --reload

# The web app alone
web:
	cd web && pnpm start

# Build the production images
image:
	docker build --tag degen-api:local api
	docker build --tag degen-marketdata:local marketdata
	docker build --tag degen-web:local web

# A shell on the dev database, as the app's role
psql:
	docker compose exec postgres psql -U degen

# Delete the dev database; the next `make dev` starts a new one
db-reset:
	docker compose down --volumes
