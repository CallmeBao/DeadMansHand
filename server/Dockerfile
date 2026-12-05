FROM python:3.12-slim

WORKDIR /app

RUN useradd --create-home --shell /bin/sh app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY game_rules.py lobby.py storage.py ws_server.py ./
RUN mkdir -p /app/data && chown -R app:app /app

USER app

EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=5s --retries=3 \
  CMD python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8080/health', timeout=3)" || exit 1

CMD ["python", "-u", "ws_server.py"]
