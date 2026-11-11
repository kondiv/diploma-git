FROM mcr.microsoft.com/dotnet/aspnet:10.0
USER root
COPY ubuntu-network.sh /tmp/ubuntu-network.sh
RUN bash /tmp/ubuntu-network.sh \
    && apt-get -o Acquire::Retries=0 \
        -o Acquire::http::Timeout=15 \
        -o APT::Update::Error-Mode=any update
