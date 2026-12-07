// A Ticket's printed serial number, e.g. #0042.
export function Serial({ id }: { id: number | string }) {
  return (
    <span className="font-mono text-sm text-muted-foreground tabular-nums">
      #{String(id).padStart(4, "0")}
    </span>
  );
}
