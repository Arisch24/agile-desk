// Admin-only pages carry the pink copy.
export function AdminHeading({ children }: { children: string }) {
  return (
    <h1 className="border-b border-ink bg-copy-pink px-3 py-2 text-xl font-semibold">
      {children}
    </h1>
  );
}
