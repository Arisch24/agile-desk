---
name: Agile Desk
description: A help desk drawn as a service order pad, where the paper colour says who may see it.
colors:
  ground: "#fbfaf6"
  sheet: "#ffffff"
  ink: "#1c2a4a"
  ink-muted: "#4a5674"
  carbon: "#f6e27a"
  copy-pink: "#f2b8c6"
  ballpoint: "#2b5fd9"
  rule: "#cfd3dd"
  control-rule: "#727b94"
  danger: "#a8261b"
typography:
  display:
    fontFamily: "Geist Variable, sans-serif"
    fontSize: "4.5rem"
    fontWeight: 600
    letterSpacing: "-0.025em"
  title:
    fontFamily: "Geist Variable, sans-serif"
    fontSize: "1.25rem"
    fontWeight: 600
  body:
    fontFamily: "Geist Variable, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 400
  serial:
    fontFamily: "Geist Mono Variable, ui-monospace, monospace"
    fontSize: "0.875rem"
rounded:
  none: "0px"
spacing:
  sm: "8px"
  md: "12px"
  lg: "16px"
components:
  button-primary:
    backgroundColor: "{colors.ballpoint}"
    textColor: "{colors.sheet}"
    rounded: "{rounded.none}"
    height: "32px"
  button-outline:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.none}"
    height: "32px"
  input:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.none}"
    height: "32px"
  badge:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.ground}"
    rounded: "{rounded.none}"
    height: "20px"
---

# Design System: Agile Desk

## Overview

**Creative North Star: "Service Order Pad"**

Every Ticket is a work order: navy ink on off-white form stock, white sheets, hairline printed rules,
square corners, serial numbers. The paper colour carries meaning, so the privacy model is visible.
The world lends type, palette, density and that one move; controls stay ordinary web controls.

**Key Characteristics:**

- Carbon yellow means staff-only. Pink means Admin-only.
- Flat sheets, one lift on a focused or hovered row.
- Running totals sit on the right in tabular figures.

## Colors

- **Form stock** (ground) and **white sheet** (sheet): page and cards.
- **Navy ink** (ink, ink-muted): all text, the top bar, heavy rules.
- **Carbon** (carbon): Internal Notes, Triage, Assignee, AI drafts and summaries.
- **Pink copy** (copy-pink): Admin page headings and the Admin tag. Ink text only.
- **Ballpoint** (ballpoint): primary actions, links, focus. Text only on ground or sheet.

**The Carbon Rule.** Nothing a Customer sees is ever on carbon.
Exception: the public landing and login pages use the three papers to label the three Roles.

**The Paper Contrast Rule.** On carbon and pink, write in ink. Ballpoint and muted text fall below
4.5:1 on one or both.

## Typography

Geist for everything, Geist Mono only for serials (`#0042`). Hierarchy comes from scale and weight.
The display size appears once, on the landing page.

## Layout

One 12-column grid inside a 72rem container, shared by the top bar and content. Content spans the
middle ten columns on large screens, all twelve below. The Agent Ticket splits 8 (thread) and
4 (carbon staff panel); the panel moves above the thread on small screens. Ticket rows split
serial, subject, status.

## Elevation & Depth

Flat. Rows rise 1px with a soft shadow on hover and focus, as a state signal only.

## Shapes

Zero radius. 1px rules; dashed rules for empty states and the tear-off perforation.

## Components

- **Buttons:** ballpoint primary, ruled white outline; press moves 1px; focus ring in ballpoint.
- **Inputs:** white, control-rule border (3:1 on ground), ballpoint caret.
- **Badges:** printed marks. Urgent and Failed are solid danger.
- **Serial:** muted mono, zero-padded to four digits.
- **Top bar:** navy; current page underlined in carbon; live state in words.
- **Stubs:** demo logins on white, carbon and pink, separated by perforation.
- **States:** skeletons while loading; dashed box that says what to do when empty.

## Do's and Don'ts

### Do:

- **Do** put new staff-only content on carbon.
- **Do** label AI output as AI.
- **Do** respect reduced motion.

### Don't:

- **Don't** use carbon or pink as decoration in the signed-in app.
- **Don't** add paper textures, smudges or handwriting fonts.
- **Don't** round corners.
