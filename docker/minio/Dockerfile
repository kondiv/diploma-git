FROM golang:1.24.8-alpine AS build

# Community Edition is source-only; use the upstream release rather than a third-party image.
ARG MINIO_VERSION=RELEASE.2025-10-15T17-29-55Z
RUN CGO_ENABLED=0 go install -trimpath \
    -ldflags="-s -w -X github.com/minio/minio/cmd.Version=2025-10-15T17:29:55Z -X github.com/minio/minio/cmd.ReleaseTag=${MINIO_VERSION}" \
    github.com/minio/minio@${MINIO_VERSION} \
    && mkdir /licenses \
    && cp /go/pkg/mod/github.com/minio/minio@*/LICENSE /licenses/LICENSE \
    && cp /go/pkg/mod/github.com/minio/minio@*/NOTICE /licenses/NOTICE

FROM alpine:3.22
RUN apk add --no-cache ca-certificates curl
COPY --from=build /go/bin/minio /usr/local/bin/minio
COPY --from=build /licenses/ /usr/share/licenses/minio/
EXPOSE 9000 9001
ENTRYPOINT ["minio"]
CMD ["server", "/data", "--console-address", ":9001"]
