// 本地 OpenAI 兼容中继：仅用于本机联调（例如本沙箱 .NET TLS 不可用时）。
// 启动：node tools/local-api-relay.mjs
// 从仓库根目录 API-key.txt 读取 Key，不写日志、不回显。
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const key = fs.readFileSync(path.join(root, "API-key.txt"), "utf8").trim();
const upstreamBase = process.env.DEEPSEEK_BASE_URL || "https://api.deepseek.com";
const port = Number(process.env.RELAY_PORT || 18080);

const server = http.createServer(async (request, response) => {
  if (request.method === "GET" && request.url === "/health") {
    response.writeHead(200, { "content-type": "text/plain" });
    response.end("ok");
    return;
  }

  if (request.method === "POST" && request.url === "/v1/chat/completions") {
    let body = "";
    for await (const chunk of request) body += chunk;

    try {
      const upstream = await fetch(upstreamBase + "/v1/chat/completions", {
        method: "POST",
        headers: {
          "content-type": "application/json",
          authorization: "Bearer " + key,
        },
        body,
      });

      response.writeHead(upstream.status, {
        "content-type": upstream.headers.get("content-type") || "text/event-stream",
        "cache-control": "no-cache",
      });

      if (!upstream.body) {
        response.end();
        return;
      }

      const reader = upstream.body.getReader();
      while (true) {
        const { done, value } = await reader.read();
        if (done) break;
        response.write(Buffer.from(value));
        if (typeof response.flush === "function") response.flush();
      }
      response.end();
    } catch (error) {
      response.writeHead(502, { "content-type": "application/json" });
      response.end(JSON.stringify({ error: { message: String(error) } }));
    }
    return;
  }

  response.writeHead(404, { "content-type": "text/plain" });
  response.end("not found");
});

server.listen(port, "127.0.0.1", () => {
  console.log("MonoTranslator local API relay listening on http://127.0.0.1:" + port);
});
