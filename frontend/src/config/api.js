// Backend location, set at build time through VITE_API_URL (see frontend/.env.example).
//  - Development default: the API's local https profile (https://localhost:7214).
//  - Production default: same origin as the frontend, e.g. behind a reverse proxy that serves /api and /hubs.
const DEV_DEFAULT_API_URL = "https://localhost:7214";

const configuredUrl = import.meta.env.VITE_API_URL;
const apiUrl =
  configuredUrl ?? (import.meta.env.DEV ? DEV_DEFAULT_API_URL : "");

/** Origin of the backend without a trailing slash ("" means same origin). */
export const API_URL = apiUrl.replace(/\/+$/, "");

/** Base URL for REST calls. */
export const API_BASE_URL = `${API_URL}/api`;

/** URL of a SignalR hub, e.g. hubUrl("notifications"). */
export const hubUrl = (hubName) => `${API_URL}/hubs/${hubName}`;
