import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
export default defineConfig({
  plugins: [react()],
  server: {
    watch: { usePolling: true, interval: 400 },
    proxy: {
      "/api": "http://127.0.0.1:8880",
      "/rooms": { target: "ws://127.0.0.1:8890", ws: true },
      "/race-rooms": { target: "ws://127.0.0.1:8891", ws: true },
      "/game": {
        target: "http://127.0.0.1:8877",
        rewrite: (p) => p.replace(/^\/game/, ""),
      },
    },
  },
});
