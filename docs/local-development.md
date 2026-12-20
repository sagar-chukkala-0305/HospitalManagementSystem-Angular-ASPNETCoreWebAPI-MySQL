# Run the API and Angular app locally

The API and Angular frontend run as separate applications. Start both to use the full application.

## Prerequisites

- Visual Studio with the ASP.NET and web development workload and IIS Express, or the .NET 8 SDK
- Node.js and npm
- MySQL running and configured for the API

The API needs a reachable `ConnectionStrings:AdminDatabase` and a `Jwt:Key` of at least 32 bytes. Configure machine-specific values with .NET user secrets or environment variables rather than committing credentials.

## Start the API

In Visual Studio, open `HospitalManagement.sln`, select the **IIS Express** launch profile for `HospitalManagement.API`, and start debugging. The API listens at `http://localhost:5000`.

Alternatively, start the API from a terminal:

```powershell
dotnet run --project backend\HospitalManagement.API\HospitalManagement.API.csproj --launch-profile HospitalManagement.API
```

In Development, Swagger is available at `http://localhost:5000/swagger`.

## Start Angular

In a second terminal:

```powershell
cd frontend\hospital-ui
npm install
npm start
```

Open `http://localhost:4200`. The frontend calls the API at `http://localhost:5000/api`; keep the API running while using Angular.
