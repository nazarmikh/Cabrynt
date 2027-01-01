FROM ghcr.io/project-osrm/osrm-backend@sha256:e1929ae2818226284d7ef007329098a30851c11528ab3712bc9c8d68da78278b

LABEL org.opencontainers.image.source="https://github.com/nazarmikh/Cabrynt"

USER root

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --system --create-home --uid 10001 osrm \
    && mkdir -p /data \
    && chown -R osrm:osrm /data

COPY start-osrm.sh /usr/local/bin/start-osrm
RUN chmod +x /usr/local/bin/start-osrm

USER osrm

ENTRYPOINT ["/usr/local/bin/start-osrm"]
