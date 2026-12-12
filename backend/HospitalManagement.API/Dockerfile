FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["backend/HospitalManagement.API/HospitalManagement.API.csproj", "backend/HospitalManagement.API/"]
COPY ["backend/HospitalManagement.BLL/HospitalManagement.BLL.csproj", "backend/HospitalManagement.BLL/"]
COPY ["backend/HospitalManagement.DAL/HospitalManagement.DAL.csproj", "backend/HospitalManagement.DAL/"]
COPY ["backend/HospitalManagement.DTO/HospitalManagement.DTO.csproj", "backend/HospitalManagement.DTO/"]
RUN dotnet restore "backend/HospitalManagement.API/HospitalManagement.API.csproj"

COPY backend/ backend/
WORKDIR /src/backend/HospitalManagement.API
RUN dotnet publish "HospitalManagement.API.csproj" --configuration Release --output /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "HospitalManagement.API.dll"]
