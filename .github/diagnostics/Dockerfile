FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER root
COPY ubuntu-network.sh /tmp/ubuntu-network.sh

FROM base AS original
RUN bash /tmp/ubuntu-network.sh \
    && apt-get -o Acquire::Retries=0 -o Acquire::http::Timeout=15 \
        -o APT::Update::Error-Mode=any update

FROM base AS azure
# Change only this disposable diagnostic image, not the application's image.
RUN sed -i 's|http://archive.ubuntu.com/ubuntu|http://azure.archive.ubuntu.com/ubuntu|g; s|http://security.ubuntu.com/ubuntu|http://azure.archive.ubuntu.com/ubuntu|g' /etc/apt/sources.list.d/ubuntu.sources \
    && cat /etc/apt/sources.list.d/ubuntu.sources \
    && apt-get -o Acquire::Retries=0 -o Acquire::http::Timeout=15 \
        -o APT::Update::Error-Mode=any update
