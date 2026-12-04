import { useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router";
import { api } from "@/api/client";
import { errorMessages } from "@/auth";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";

export default function NewTicket() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [subject, setSubject] = useState("");
  const [message, setMessage] = useState("");
  const [errors, setErrors] = useState<string[]>([]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    const { data, error, response } = await api.POST("/api/tickets", {
      body: { subject, message },
    });
    // A bodyless failure leaves `error` undefined, so check the status. The form keeps what was typed.
    if (!response.ok || !data) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["tickets"] });
    navigate(`/tickets/${data.id}`);
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-3">
      <h1 className="text-xl font-semibold">New Ticket</h1>
      <Label htmlFor="subject">Subject</Label>
      <Input
        id="subject"
        value={subject}
        onChange={(e) => setSubject(e.target.value)}
        maxLength={200}
        required
      />
      <Label htmlFor="message">Message</Label>
      <Textarea
        id="message"
        value={message}
        onChange={(e) => setMessage(e.target.value)}
        maxLength={5000}
        rows={8}
        required
      />
      {errors.map((m) => (
        <p key={m} role="alert" className="text-sm text-red-600">
          {m}
        </p>
      ))}
      <Button type="submit" className="self-start">
        Raise Ticket
      </Button>
    </form>
  );
}
