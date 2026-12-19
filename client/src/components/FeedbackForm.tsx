import { useState } from "react";

interface Props {
  feedback: string;
  rating: number | null;
  busy?: boolean;
  onSave: (feedback: string, rating: number) => void;
}

export function FeedbackForm({ feedback, rating, busy = false, onSave }: Props) {
  const [text, setText] = useState(feedback);
  const [score, setScore] = useState(rating);

  return (
    <form
      className="stacked"
      onSubmit={(e) => {
        e.preventDefault();
        if (score) onSave(text, score);
      }}
    >
      <label>
        What did you learn?
        <textarea rows={4} value={text} maxLength={4000} required placeholder="Stick to skills and examples relevant to the job." onChange={(e) => setText(e.target.value)} />
      </label>
      <fieldset className="rating">
        <legend>Rating, from 1 (weak) to 5 (excellent)</legend>
        {[1, 2, 3, 4, 5].map((n) => (
          <button key={n} type="button" aria-pressed={score === n} onClick={() => setScore(n)}>
            {n}
          </button>
        ))}
      </fieldset>
      <button type="submit" className="primary" disabled={busy || !score || !text.trim()}>
        Save feedback
      </button>
    </form>
  );
}
