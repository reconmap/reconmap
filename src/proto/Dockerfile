# Code generators for the protobuf schemas. Used by `make proto`; not published.
# protoc sets the version of the C# code: 37.x needs the Google.Protobuf 3.37.x package.
FROM golang:1.27-bookworm AS go
RUN GOBIN=/out go install google.golang.org/protobuf/cmd/protoc-gen-go@v1.36.12

FROM node:24-bookworm-slim
ARG PROTOC_VERSION=37.1
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl unzip \
    && rm -rf /var/lib/apt/lists/*
RUN case "$(uname -m)" in aarch64) arch=aarch_64 ;; *) arch=x86_64 ;; esac \
    && curl -fsSLo /tmp/protoc.zip "https://github.com/protocolbuffers/protobuf/releases/download/v${PROTOC_VERSION}/protoc-${PROTOC_VERSION}-linux-${arch}.zip" \
    && unzip -q /tmp/protoc.zip -d /usr/local \
    && chmod -R a+rX /usr/local/bin/protoc /usr/local/include \
    && rm /tmp/protoc.zip
RUN npm install --global @bufbuild/protoc-gen-es@2.17.0
COPY --from=go /out/protoc-gen-go /usr/local/bin/
