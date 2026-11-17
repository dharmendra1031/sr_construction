(function (root) {
  "use strict";

  function parse(text) {
    if (typeof text !== "string" || text.length > 100000)
      throw new Error("CSV file must be a text file under 100 KB.");

    const rows = [];
    let row = [], field = "", quoted = false, closed = false;
    const input = text.replace(/^\uFEFF/, "");

    function endField() {
      row.push(field);
      field = "";
      closed = false;
    }
    function endRow() {
      endField();
      rows.push(row);
      row = [];
    }
    for (let i = 0; i < input.length; i++) {
      const char = input[i];
      if (quoted) {
        if (char === '"' && input[i + 1] === '"') {
          field += '"';
          i++;
        } else if (char === '"') {
          quoted = false;
          closed = true;
        } else {
          field += char;
        }
      } else if (char === ",") {
        endField();
      } else if (char === "\n" || char === "\r") {
        endRow();
        if (char === "\r" && input[i + 1] === "\n") i++;
      } else if (char === '"') {
        if (field || closed) throw new Error("Invalid CSV quoting.");
        quoted = true;
      } else if (closed) {
        throw new Error("Unexpected characters after quoted value.");
      } else {
        field += char;
      }
    }
    if (quoted) throw new Error("Unclosed quoted CSV value.");
    if (row.length || field || closed) endRow();

    const headers = ["date", "reference", "direction", "amount", "description"];
    if (!rows.length || rows[0].length !== headers.length ||
        rows[0].some((value, index) =>
          value.trim().toLowerCase() !== headers[index]))
      throw new Error("CSV headers must be: Date,Reference,Direction,Amount,Description.");

    const lines = rows.slice(1);
    if (lines.length < 1 || lines.length > 200)
      throw new Error("CSV must contain between 1 and 200 statement rows.");

    const references = new Set();
    return lines.map((values, index) => {
      const number = index + 2;
      if (values.length !== 5)
        throw new Error("CSV line " + number + " must have five columns.");
      const [date, ref, mode, value, narration] = values.map(v => v.trim());
      const validDate = /^\d{4}-\d{2}-\d{2}$/.test(date) &&
        !Number.isNaN(Date.parse(date)) &&
        new Date(date + "T00:00:00Z").toISOString().slice(0, 10) === date;
      const reference = ref.toUpperCase();
      const direction = mode.toLowerCase() === "in" ? "In" :
        mode.toLowerCase() === "out" ? "Out" : "";
      if (!validDate || !reference || reference.length > 100 ||
          !direction || !/^\d+(?:\.\d{1,2})?$/.test(value) ||
          Number(value) <= 0 || Number(value) > 1000000000000 ||
          narration.length > 300)
        throw new Error("Invalid statement data on CSV line " + number + ".");
      if (references.has(reference))
        throw new Error("Duplicate bank reference on CSV line " + number + ".");
      references.add(reference);
      return {
        transactionDate: date, reference, direction,
        amount: Number(value), description: narration
      };
    });
  }

  root.SR_BANK_CSV = { parse };
})(window);
