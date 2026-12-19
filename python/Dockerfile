FROM python:3.12-slim
WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt
COPY app ./app
# Não roda como root: se a aplicação for comprometida, o invasor não ganha o contêiner inteiro
RUN useradd --create-home --uid 10001 trilha && mkdir -p /data && chown -R trilha:trilha /data /app
USER trilha
ENV TRILHA_DATABASE_URL=sqlite:////data/trilha.db \
    TRILHA_PASTA_MATERIAIS=/data/materiais
VOLUME /data
EXPOSE 8000
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
