# Host the API and Angular frontend as separate IIS sites

This setup publishes the ASP.NET Core API and Angular frontend independently. The examples use the API at `http://localhost:5000` and Angular at `http://localhost` (IIS port 80). Use HTTPS and your actual host names for a production deployment.

## Requirements

- IIS with Static Content enabled
- The .NET 8 Hosting Bundle installed on the IIS server
- IIS URL Rewrite Module installed for Angular's client-side routes
- MySQL reachable by the API

After installing the Hosting Bundle, restart IIS.

## Configure the API

1. Publish the API from the repository root:

   ```powershell
   dotnet publish backend\HospitalManagement.API\HospitalManagement.API.csproj --configuration Release --output .\publish\HospitalManagement.API
   ```

   The publish output includes the ASP.NET Core Module `web.config`.
2. Create an IIS website pointing to the publish directory. Bind it to the API host/port, for example `http://localhost:5000`.
3. Use an application pool with **No Managed Code**.
4. Configure the API's production settings, including `ConnectionStrings:AdminDatabase`, a secure `Jwt:Key` (at least 32 bytes), and `Cors:AllowedOrigins` with the exact Angular site origin. For example:

   ```json
   {
     "Cors": {
       "AllowedOrigins": [ "http://localhost" ]
     }
   }
   ```

   Keep credentials out of source control; use production environment variables or a protected configuration provider.

## Configure Angular

1. Set `apiBaseUrl` in `frontend\hospital-ui\src\environments\environment.production.ts` to the API's full URL ending in `/api`. For example:

   ```typescript
   export const environment = {
     apiBaseUrl: 'http://localhost:5000/api'
   };
   ```
2. Build Angular:

   ```powershell
   cd frontend\hospital-ui
   npm ci
   npm run build
   ```
3. Create a separate IIS website pointing to `frontend\hospital-ui\dist\hospital-ui\browser`. Bind it to the frontend host/port, for example `http://localhost` on port 80.
4. The build copies `src\web.config` into the site root so Angular routes fall back to `index.html`. The IIS URL Rewrite Module must be installed.

For HTTPS or non-local host names, update `apiBaseUrl` to the HTTPS API URL, set the API's allowed CORS origin to the HTTPS Angular origin (including any non-default port), rebuild Angular, and configure matching HTTPS bindings and certificates in IIS.

Both sites must be running, and the API site must be able to connect to MySQL.
