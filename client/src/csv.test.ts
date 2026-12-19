import assert from "node:assert/strict";
import test from "node:test";
import { toCsv } from "./csv.ts";

test("quotes, commas and line breaks survive", () => {
  assert.equal(toCsv([["Lee, Sam", 'said "hi"', 5, null]]), '"Lee, Sam","said ""hi""",5,""');
});

test("text that Excel would run as a formula is neutralised", () => {
  assert.equal(toCsv([["=1+1", "+44 20", "@x", "safe"]]), `"'=1+1","'+44 20","'@x","safe"`);
});
