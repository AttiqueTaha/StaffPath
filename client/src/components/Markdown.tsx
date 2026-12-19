import type { ReactNode } from "react";

// The small part of Markdown the assistant is told to use: paragraphs, lists, headings and
// bold. Built from React elements, so model output can never inject HTML.

function inline(text: string): ReactNode[] {
  return text.split(/(\*\*[^*]+\*\*)/g).map((part, i) =>
    part.startsWith("**") && part.endsWith("**") && part.length > 4 ? <strong key={i}>{part.slice(2, -2)}</strong> : part,
  );
}

export function Markdown({ text }: { text: string }) {
  const blocks: ReactNode[] = [];
  let items: { text: string; number?: number; nested: boolean }[] = [];

  const flush = () => {
    if (items.length === 0) return;
    const list = items;
    items = [];
    blocks.push(
      <ul key={blocks.length}>
        {list.map((item, i) => (
          <li key={i} className={item.nested ? "nested" : undefined} data-marker={item.number ? `${item.number}.` : "•"}>
            {inline(item.text)}
          </li>
        ))}
      </ul>,
    );
  };

  for (const line of text.split("\n")) {
    const item = line.match(/^(\s*)(?:[-*•]|(\d+)[.)])\s+(.*)$/);
    if (item) {
      items.push({ text: item[3], number: item[2] ? Number(item[2]) : undefined, nested: item[1].length >= 2 });
      continue;
    }
    if (line.trim() === "") continue;
    flush();
    const heading = line.match(/^#{1,6}\s+(.*)$/);
    blocks.push(<p key={blocks.length}>{heading ? <strong>{heading[1].replaceAll("**", "")}</strong> : inline(line)}</p>);
  }
  flush();

  return <div className="markdown">{blocks}</div>;
}
