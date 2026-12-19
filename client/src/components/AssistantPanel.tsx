import { useEffect, useRef, useState } from "react";
import { api } from "../api/client";
import { count, errorText, plainText } from "../format";
import { useVoiceRecorder } from "../hooks/useVoiceRecorder";
import type { ChatResponse, Job, JobCandidate } from "../types";
import { Icon } from "./Icon";
import { Markdown } from "./Markdown";

const TOOL_LABEL: Record<string, string> = {
  search_candidates: "Searched resumes",
  get_candidate_profile: "Read a resume",
  rank_candidates: "Ranked candidates",
  compare_candidates: "Compared candidates",
  get_candidate_gaps: "Checked for gaps",
  get_hiring_status: "Checked hiring stages",
};

const canSpeak = "speechSynthesis" in window;

interface Turn {
  id: string;
  question: string;
  response: ChatResponse;
}

interface Props {
  job: Job | null;
  top: JobCandidate[];
  open: boolean;
  onClose: () => void;
  onSelect: (id: string) => void;
  onAnswered: () => void;
}

// Stays mounted while closed so the conversation survives. App gives it key={job.id}, so each
// job starts its own conversation.
export function AssistantPanel({ job, top, open, onClose, onSelect, onAnswered }: Props) {
  const [question, setQuestion] = useState("");
  const [turns, setTurns] = useState<Turn[]>([]);
  const [pending, setPending] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [speakingId, setSpeakingId] = useState<string | null>(null);
  const voice = useVoiceRecorder();
  const { cancel: cancelVoice } = voice;
  const input = useRef<HTMLInputElement>(null);
  const end = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (open) {
      input.current?.focus();
      return;
    }
    if (canSpeak) window.speechSynthesis.cancel();
    cancelVoice();
  }, [open, cancelVoice]);

  // Speech is a window-level queue: it keeps talking after unmount unless cancelled.
  useEffect(() => () => void (canSpeak && window.speechSynthesis.cancel()), []);

  useEffect(() => {
    end.current?.scrollIntoView({ block: "end" });
  }, [turns, pending]);

  async function ask(text: string) {
    const q = text.trim();
    if (!q || pending) return;

    setPending(q);
    setQuestion("");
    setError(null);
    try {
      const response = await api.ask(q, job?.id ?? null, turns.at(-1)?.response.conversationId ?? null);
      setTurns((t) => [...t, { id: crypto.randomUUID(), question: q, response }]);
      onAnswered();
    } catch (e) {
      setError(errorText(e));
      setQuestion(q);
    } finally {
      setPending(null);
    }
  }

  function toggleSpeech(turn: Turn) {
    window.speechSynthesis.cancel();
    if (speakingId === turn.id) return setSpeakingId(null);

    const utterance = new SpeechSynthesisUtterance(plainText(turn.response.answer));
    utterance.onend = () => setSpeakingId((id) => (id === turn.id ? null : id));
    utterance.onerror = utterance.onend;
    setSpeakingId(turn.id);
    window.speechSynthesis.speak(utterance);
  }

  const suggestions =
    job && top.length > 1
      ? [
          "Who should I interview first, and why?",
          `Compare ${top[0].candidate.profile.name} and ${top[1].candidate.profile.name}`,
          `Write interview questions for ${top[0].candidate.profile.name}`,
        ]
      : ["Who has experience with cloud platforms?", "Who has mentored other engineers?"];

  const micLabel = !voice.isSupported ? "Voice input needs Chrome or Edge" : voice.isRecording ? "Stop recording" : "Ask by voice";

  return (
    <aside className={`assistant${open ? " open" : ""}`} inert={!open} aria-label="Assistant" onKeyDown={(e) => e.key === "Escape" && onClose()}>
      <header>
        <h2>Assistant</h2>
        <button type="button" className="icon-button" onClick={onClose} aria-label="Close assistant">
          <Icon name="close" />
        </button>
      </header>

      <div className="conversation" aria-live="polite">
        {turns.length === 0 && !pending && (
          <div className="suggestions">
            <p>{job ? `Ask about the candidates for ${job.title}.` : "Ask about anyone in your resumes. Open a job to rank and compare them."}</p>
            {suggestions.map((s) => (
              <button key={s} type="button" onClick={() => ask(s)}>
                {s}
              </button>
            ))}
          </div>
        )}

        {turns.map((turn) => (
          <article key={turn.id}>
            <p className="question">{turn.question}</p>
            {turn.response.toolCalls.length > 0 && (
              <details>
                <summary>
                  {[...new Set(turn.response.toolCalls.map((c) => TOOL_LABEL[c.toolName] ?? c.toolName))].join(", ")}
                  {turn.response.toolCalls.length > 1 && ` (${count(turn.response.toolCalls.length, "step")})`}
                </summary>
                {turn.response.toolCalls.map((call, i) => (
                  <div key={i} className="tool-call">
                    <code>
                      {call.toolName} {call.arguments}
                    </code>
                    <pre>{call.result}</pre>
                  </div>
                ))}
              </details>
            )}
            <Markdown text={turn.response.answer} />
            <div className="answer-actions">
              {turn.response.candidates.map((c) => (
                <button key={c.id} type="button" className="chip" onClick={() => onSelect(c.id)}>
                  {c.name}
                </button>
              ))}
              {canSpeak && (
                <button type="button" className="icon-button" onClick={() => toggleSpeech(turn)} aria-label={speakingId === turn.id ? "Stop reading" : "Read aloud"} title={speakingId === turn.id ? "Stop reading" : "Read aloud"}>
                  <Icon name={speakingId === turn.id ? "stop" : "speaker"} />
                </button>
              )}
            </div>
          </article>
        ))}

        {pending && (
          <article>
            <p className="question">{pending}</p>
            <p className="thinking">
              <span className="progress" />
              Checking the resumes…
            </p>
          </article>
        )}
        <div ref={end} />
      </div>

      {(error ?? voice.error) && (
        <p className="notice error" role="alert">
          {error ?? voice.error}
        </p>
      )}

      <form
        onSubmit={(e) => {
          e.preventDefault();
          void ask(question);
        }}
      >
        <input
          ref={input}
          id="assistant-question"
          aria-label="Question"
          value={question}
          maxLength={2000}
          autoComplete="off"
          placeholder={voice.isRecording ? "Listening…" : "Ask about your candidates"}
          onChange={(e) => setQuestion(e.target.value)}
        />
        <button type="button" className={`icon-button${voice.isRecording ? " recording" : ""}`} disabled={!voice.isSupported || pending !== null} aria-label={micLabel} title={micLabel} onClick={() => (voice.isRecording ? voice.stop() : voice.start(ask))}>
          <Icon name={voice.isRecording ? "stop" : "mic"} />
        </button>
        <button type="submit" className="send" disabled={!question.trim() || pending !== null} aria-label="Send">
          <Icon name="send" />
        </button>
      </form>
      <p className="assistant-note">The assistant can make mistakes. Check the scores and evidence before you decide.</p>
    </aside>
  );
}
