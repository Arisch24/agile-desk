const screens = [
  {
    src: "/screens/queue.png",
    alt: "The Agent Queue: four sample Tickets with serial numbers, Status and AI Triage.",
    caption: "The Queue",
  },
  {
    src: "/screens/ticket.png",
    alt: "A sample Ticket for an Agent: thread, Internal Note, AI draft and the staff-only Triage panel.",
    caption: "A Ticket, as an Agent sees it",
  },
];

export function LandingScreens() {
  return (
    <section className="border-t border-ink py-12">
      <h2 className="text-2xl font-semibold">What it looks like</h2>
      <div className="mt-4 grid items-start gap-4 md:grid-cols-2">
        {screens.map((s) => (
          <figure key={s.src} className="flex flex-col gap-2">
            <img
              src={s.src}
              alt={s.alt}
              loading="lazy"
              className="w-full border border-ink/40"
            />
            <figcaption className="text-xs text-muted-foreground">
              {s.caption}. Screenshot with sample data.
            </figcaption>
          </figure>
        ))}
      </div>
    </section>
  );
}
