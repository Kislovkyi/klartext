export const language = () => (navigator.language.toLowerCase().startsWith("de") ? "de" : "en");

export const example = () => location.hash.slice(1);

export function describe(language, title) {
  document.documentElement.lang = language;
  document.title = title;
}

export const print = () => window.print();

export const copy = (text) => navigator.clipboard.writeText(text);

export function save(name, type, bytes) {
  const link = document.createElement("a");
  link.href = URL.createObjectURL(new Blob([bytes], { type }));
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 10_000);
}
