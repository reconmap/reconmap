
.PHONY: docs-serve
docs-serve: deps-install
	zensical serve

.PHONY: deps-install
deps-install:
	pip install -r requirements.txt

.PHONY: docs-build
docs-build:
	zensical build --clean --strict

