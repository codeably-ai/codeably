import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import { compileSecretShapes, type SecretShape } from "@/lib/secretShapes";
import { DialogComposer } from "../DialogComposer";
import type { ComposerSecretStore } from "../SecretShapeNotice";

// 2026-12-14-666ce: a message holding a known secret shape is held on send with its text kept; Store as moves the value to
// the surface's store and leaves ${NAME} in the text; a failed store keeps the text as it was.
const FILE = resolve(process.cwd(), "../backend/AgentSmith.Application/Resources/SecretShapes/secret-shapes.json");
const compiled = compileSecretShapes((JSON.parse(readFileSync(FILE, "utf8")) as { shapes: SecretShape[] }).shapes);

vi.mock("@/lib/secretShapes", async (original) => ({
  ...(await original<typeof import("@/lib/secretShapes")>()),
  useSecretShapes: () => compiled,
}));

const KEY = "AKIAIOSFODNN7EXAMPLE";

function write(text: string, store?: ComposerSecretStore) {
  const onSend = vi.fn();
  render(<DialogComposer onSend={onSend} secretStore={store} />);
  fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: text } });
  fireEvent.click(screen.getByTestId("dialog-composer-send"));
  return onSend;
}

describe("DialogComposer secret check", () => {
  it("DialogComposer_AMatchedSend_IsHeldWithTheLabel_AndWithoutAStoreSaysWhatToDo", () => {
    const onSend = write(`the key is ${KEY}`);

    expect(onSend).not.toHaveBeenCalled();
    expect(screen.getByTestId("dialog-composer-secret")).toHaveTextContent("an AWS access key id");
    expect(screen.getByTestId("dialog-composer-secret-instead")).toHaveTextContent("${AWS_ACCESS_KEY_ID}");
    expect(screen.getByTestId("dialog-composer-text")).toHaveValue(`the key is ${KEY}`);
  });

  it("DialogComposer_StoreAs_StoresTheValue_AndTheTextReadsTheReference", async () => {
    const store = vi.fn().mockResolvedValue(undefined);
    const onSend = write(`the key is ${KEY} ok`, { owner: "alpha", mayStore: true, store });

    fireEvent.click(screen.getByTestId("dialog-composer-secret-store"));

    await waitFor(() => expect(screen.getByTestId("dialog-composer-text")).toHaveValue("the key is ${AWS_ACCESS_KEY_ID} ok"));
    expect(store).toHaveBeenCalledWith("AWS_ACCESS_KEY_ID", KEY);
    expect(screen.queryByTestId("dialog-composer-secret")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("dialog-composer-send"));
    expect(onSend).toHaveBeenCalledWith("the key is ${AWS_ACCESS_KEY_ID} ok");
  });

  it("DialogComposer_AFailedStore_KeepsTheText_AndSaysWhy", async () => {
    const store = vi.fn().mockRejectedValue(new ApiResponseError("/api/projects/alpha/secrets", 400, "HTTP 400", "the name is taken"));
    write(`the key is ${KEY}`, { owner: "alpha", mayStore: true, store });

    fireEvent.click(screen.getByTestId("dialog-composer-secret-store"));

    expect(await screen.findByTestId("dialog-composer-secret-error")).toHaveTextContent("the name is taken");
    expect(screen.getByTestId("dialog-composer-text")).toHaveValue(`the key is ${KEY}`);
  });

  it("DialogComposer_AStoreTheCallerMayNotWrite_SaysWho", () => {
    write(KEY, { owner: "alpha", mayStore: false, store: vi.fn() });

    expect(screen.queryByTestId("dialog-composer-secret-store")).not.toBeInTheDocument();
    expect(screen.getByTestId("dialog-composer-secret-instead")).toHaveTextContent("secrets.write in alpha");
  });
});
