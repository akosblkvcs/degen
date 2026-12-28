.PHONY: check lint types test fmt install dev api marketdata web image psql db-reset

# Everything CI checks
check: lint types test

# Formatting and lint rules
lint:
	cd api && dotnet csharpier check .
	cd marketdata && uv run ruff format --check . && uv run ruff check .
	cd web && pnpm exec prettier --check .

# Types, strict
types:
	cd api && dotnet build
	cd marketdata && uv run mypy .
	cd web && pnpm exec ngc --project tsconfig.app.json --noEmit

# Tests
test:
	cd web && pnpm test --watch=false

# Format, and fix what lints
fmt:
	cd api && dotnet csharpier format .
	cd marketdata && uv run ruff format . && uv run ruff check --fix .
	cd web && pnpm exec prettier --write .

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
