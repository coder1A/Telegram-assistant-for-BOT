FROM python:3.11-slim

WORKDIR /app

# Dependencylarni o'rnatish
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

# Loyiha fayllarini ko'chirish
COPY . .

# Port
EXPOSE 8000

# Server ishga tushirish
CMD ["python", "server.py"]
