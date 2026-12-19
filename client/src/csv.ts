// A cell starting with one of these is run as a formula by Excel. Resume text is written by
// strangers, so those cells get a leading apostrophe, which Excel shows as plain text.
const FORMULA = /^[=+\-@\t\r]/;

export function toCsv(rows: (string | number | null)[][]): string {
  const cell = (value: string | number | null) => {
    if (typeof value === "number") return String(value);
    const text = value ?? "";
    return `"${(FORMULA.test(text) ? `'${text}` : text).replaceAll('"', '""')}"`;
  };
  return rows.map((row) => row.map(cell).join(",")).join("\r\n");
}

export function downloadCsv(name: string, rows: (string | number | null)[][]) {
  // The marker at the start makes Excel read accented letters correctly.
  const url = URL.createObjectURL(new Blob(["\uFEFF", toCsv(rows)], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `${name.replace(/[^\w\- ]+/g, "").trim() || "candidates"}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}
