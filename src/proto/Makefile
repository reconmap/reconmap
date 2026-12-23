include ../../mk/common.mk

IMAGE := reconmap/protoc:dev
PROTO_DIR := reconmap/runner/v1

GO_OUT := runner/internal/protocol
CSHARP_OUT := server/Api/Infrastructure/Runners/Protocol
TS_OUT := dashboard/src/services/runner/protocol

.DEFAULT_GOAL := generate

# The generated code is committed, because each component is built from its own directory.
.PHONY: generate
generate:
	docker build -t $(IMAGE) .
	mkdir -p ../$(GO_OUT) ../$(CSHARP_OUT) ../$(TS_OUT)
	docker run --rm -u $(shell id -u):$(shell id -g) -v $(abspath $(CURDIR)/..):/src -w /src $(IMAGE) \
		protoc -I proto \
		--go_out=$(GO_OUT) --go_opt=module=reconmap/runner/internal/protocol \
		--csharp_out=$(CSHARP_OUT) \
		$(PROTO_DIR)/channel.proto $(PROTO_DIR)/terminal.proto
	# The browser only speaks the terminal protocol.
	docker run --rm -u $(shell id -u):$(shell id -g) -v $(abspath $(CURDIR)/..):/src -w /src $(IMAGE) \
		protoc -I proto/$(PROTO_DIR) \
		--es_out=$(TS_OUT) --es_opt=target=ts \
		terminal.proto
