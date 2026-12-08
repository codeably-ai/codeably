// Local development: the api (nest --watch on port 3000) and the web (vite on port 5173, which forwards /api to the
// api) side by side. Open http://localhost:5173. Ctrl+C stops both.
import { spawn } from "node:child_process";

const npm = process.platform === "win32" ? "npm.cmd" : "npm";
const children = [
  spawn(npm, ["run", "start:dev", "--workspace", "api"], { stdio: "inherit", env: { ...process.env, PORT: "3000" } }),
  spawn(npm, ["run", "dev", "--workspace", "web"], { stdio: "inherit" }),
];

const stop = () => children.forEach((child) => child.kill());
process.on("SIGINT", stop);
process.on("SIGTERM", stop);
children.forEach((child) => child.on("exit", (code) => { stop(); process.exitCode = code ?? 0; }));
