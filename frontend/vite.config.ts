import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

const backendProxy = {
  "/api": {
    target: "http://127.0.0.1:5088",
    changeOrigin: true,
  },
};

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    host: "0.0.0.0",
    port: 43123,
    strictPort: true,
    proxy: backendProxy,
  },
  preview: {
    host: "0.0.0.0",
    port: 43123,
    strictPort: true,
    proxy: backendProxy,
  },
});
