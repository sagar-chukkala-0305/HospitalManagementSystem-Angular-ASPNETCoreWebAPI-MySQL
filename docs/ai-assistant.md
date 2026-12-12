# Hospital AI Copilot

The AI Copilot is a local-development feature of the Angular and ASP.NET Core applications. It does not require Azure or AWS.

## Features

- OpenAI Responses API chat with function calling.
- Facility-scoped patient, appointment, encounter, medication, provider, laboratory, billing, and work-queue queries through existing authenticated backend services.
- Preview-and-confirm create/update/cancel flows for operational records; actions are permission-checked again when confirmed.
- Portal administration lookups, filtered by the current user's access.
- Read-only MCP tools at `/mcp`, protected by the existing JWT authentication.
- Speech transcription through OpenAI; spoken responses use the browser's built-in speech synthesis.
- Fictional image generation through OpenAI's Image API.
- PDF, DOCX, XLSX, TXT, Markdown, XML, JSON, CSV, and image OCR/document Q&A using OpenAI embeddings and a local Qdrant instance.
- Video generation through Google's current Gemini Omni Interactions API. The older Veo Gemini API has been retired.

## Privacy and safety

Hospital data queries use the selected portal/facility and the existing MySQL-backed BLL services. Query results are returned to the browser and are not passed into the OpenAI tool loop. The AI action preview is held in API memory for five minutes and can be consumed once by the same authenticated user; an API restart clears pending previews. Existing resource permissions and facility assignment checks apply when the preview is created and confirmed. Deletes use the module's existing cancel, void, discontinue, or deactivate behavior where available.

General chat sends only the latest prompt to OpenAI. Audio transcription, document Q&A, and image/video generation also send their inputs to configured external providers. Do not use those external-provider features with real patient information; use the local facility query tools for hospital records. The MCP tools still return synthetic examples only. This feature is not represented as HIPAA-compliant and is not for diagnosis, prescribing, or clinical decisions.

## Local setup

1. Start a local Qdrant instance with Docker:

   ```powershell
   docker run --name hospital-ai-qdrant --detach `
     --publish 127.0.0.1:6333:6333 `
     --volume hospital-ai-qdrant:/qdrant/storage `
     qdrant/qdrant
   ```

2. Set provider keys in the same PowerShell window used to run the API. Do not commit keys or paste them into chat:

   ```powershell
   $env:OpenAI__ApiKey = "<your OpenAI API key>"
   $env:Google__ApiKey = "<your Google AI API key>"
   ```

3. Start the API and frontend:

   ```powershell
   dotnet run --project .\backend\HospitalManagement.API\HospitalManagement.API.csproj --urls http://localhost:5080
   ```

   ```powershell
   Set-Location .\frontend\hospital-ui
   npm start -- --host localhost --port 4200
   ```

4. Sign in, select a portal and facility, then open **AI Copilot** from the navigation. Document Q&A checks Qdrant only when you choose **Load documents**; the facility chat does not depend on Qdrant.

Provider model names and the Qdrant URL are configurable in `appsettings.json`. API keys are read from `OpenAI:ApiKey` and `Google:ApiKey` (PowerShell environment variables `OpenAI__ApiKey` and `Google__ApiKey`).

## Try it

- Select a portal and facility, then ask `How many patients?`, `Search patients named Jordan`, or `Show today's appointments`.
- Ask `Give me total patients data` to receive both the facility count and up to 100 matching records. Count-only prompts such as `How many patients?` return just the count. Minor spelling errors, including adjacent-letter transpositions, in resource names are also routed to local data search.
- Ask `List encounters`, `Search medications named Example`, or `Count bills`.
- A supported write can be proposed as a JSON command, for example:

  ```text
  Create appointment {"patientId":123,"providerId":456,"appointmentDate":"2026-12-10T09:00:00","appointmentType":"Follow-up","reason":"Routine visit","status":"Scheduled"}
  ```

  Review the preview and click **Confirm change**. For updates use `Update appointment 123 { ... }`; for cancellation use `Delete appointment 123`. Patient, encounter, medication, provider, lab, bill, and pharmacy/laboratory queue write commands follow their existing request DTOs. User, role, authorization, session, and login-security mutations are not exposed through AI chat.
- Use **Use voice** to record a short synthetic-data prompt. Review the transcript before sending it.
- Upload a synthetic PDF or text file, then ask a question grounded in that document.
- Enter a fictional, non-clinical video prompt. Video generation requires provider access and can incur charges.
- Generate a fictional, non-clinical image. Image generation may require organization verification and can incur charges.

Scanned/image-only PDFs are not OCR'd; upload a synthetic PNG/JPG/WebP image or a text-based PDF instead.

MCP clients connect to `http://localhost:5080/mcp` and must send the same authenticated JWT used by the API. The exposed tools are `search_demo_patients`, `list_demo_appointments`, and `get_demo_medications`; they only return fictional examples.
