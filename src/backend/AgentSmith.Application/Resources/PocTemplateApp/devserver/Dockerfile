# codeably's sign-in guard for a published PoC (image poc-guard, built by codeably's release from this folder, never from a
# PoC): the 'published' role of src/main.js in front of the app's container in the same pod. It needs nothing but Node's own
# modules. 2026-12-20-7534a.
FROM node:24-bookworm-slim
ENV NODE_ENV=production \
    PORT=8080
COPY src /opt/codeably-guard/src
USER 10001
EXPOSE 8080
CMD ["node", "/opt/codeably-guard/src/main.js", "published"]
