# 1. React panel
FROM node:22-alpine AS frontend
WORKDIR /src
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# 2. ASP.NET Core backend
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS backend
WORKDIR /src
COPY backend/SupportBot.csproj ./
RUN dotnet restore
COPY backend/ ./
RUN dotnet publish -c Release -o /out

# 3. Ishga tushiriladigan image
FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=backend /out ./
COPY --from=frontend /src/dist ./wwwroot

# Port
EXPOSE 8000

# Server ishga tushirish
CMD ["dotnet", "SupportBot.dll"]
