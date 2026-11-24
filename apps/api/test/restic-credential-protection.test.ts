import { randomBytes } from "node:crypto";
import { describe, expect, it } from "vitest";
import { protectResticCredential, unprotectResticCredential } from "../src/services/restic-credential-protection.js";

const id = "a".repeat(64);
const error = { code: "BACKUP_CREDENTIAL_UNAVAILABLE" };

describe("restic credential protection", () => {
  it.each([Buffer.alloc(0), Buffer.alloc(1025, 1), Buffer.from("invalid\npassword"), Buffer.from([1, 0, 2])])(
    "rejects credentials that cannot be passed safely to the engine", async password => {
      await expect(protectResticCredential(id, password)).rejects.toMatchObject(error);
    });

  it("rejects a malformed repository binding", async () => {
    await expect(protectResticCredential("wrong-id", Buffer.from("fixture"))).rejects.toMatchObject(error);
  });

  it.skipIf(process.platform !== "win32")("round-trips through Windows DPAPI and rejects another repository or corrupt ciphertext", async () => {
    const password = Buffer.from(randomBytes(24).toString("hex"));
    let sealed: Buffer | undefined, opened: Buffer | undefined;
    try {
      sealed = await protectResticCredential(id, password);
      expect(sealed.includes(password)).toBe(false);
      opened = await unprotectResticCredential(id, sealed);
      expect(opened.equals(password)).toBe(true);
      await expect(unprotectResticCredential("b".repeat(64), sealed)).rejects.toMatchObject(error);
      await expect(unprotectResticCredential(id, sealed.subarray(0, sealed.length - 1))).rejects.toMatchObject(error);
    } finally {
      password.fill(0);
      sealed?.fill(0);
      opened?.fill(0);
    }
  });
});
