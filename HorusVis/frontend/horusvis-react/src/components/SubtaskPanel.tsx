import React, { useCallback, useEffect, useState } from "react";
import {
  SUBTASK_STATES,
  subtasksService,
  type Subtask,
} from "../services/subtasksService";

interface SubtaskPanelProps {
  taskId: string;
  // Called after a subtask is added, saved or deleted, so task progress can be reloaded.
  onChanged?: () => void;
}

const INPUT_CLASS =
  "w-full rounded-lg border border-outline-variant bg-surface-container-lowest px-2 py-1.5 text-sm text-on-surface outline-none focus:border-primary";

const HOUR_FIELDS = [
  { key: "estimateHours", label: "Estimate (h)" },
  { key: "toDoHours", label: "To do (h)" },
  { key: "actualHours", label: "Actual (h)" },
] as const;

const toHours = (value: string) => Number(value || 0);

const Field = ({
  label,
  className = "",
  children,
}: {
  label: string;
  className?: string;
  children: React.ReactNode;
}) => (
  <label className={`block space-y-1 ${className}`}>
    <span className="text-[10px] font-black uppercase tracking-widest text-outline">
      {label}
    </span>
    {children}
  </label>
);

const SubtaskRow = ({
  subtask,
  busy,
  onSave,
  onDelete,
}: {
  subtask: Subtask;
  busy: boolean;
  onSave: (subtask: Subtask) => void;
  onDelete: (subtask: Subtask) => void;
}) => {
  const [title, setTitle] = useState(subtask.title);
  const [state, setState] = useState(subtask.state);
  const [dueDate, setDueDate] = useState(subtask.dueDate ?? "");
  const [hours, setHours] = useState({
    estimateHours: String(subtask.estimateHours),
    toDoHours: String(subtask.toDoHours),
    actualHours: String(subtask.actualHours),
  });

  return (
    <form
      className="grid grid-cols-2 gap-2 rounded-xl bg-surface-container-low p-3 md:grid-cols-5"
      onSubmit={(event) => {
        event.preventDefault();
        onSave({
          ...subtask,
          title,
          state,
          dueDate: dueDate || null,
          estimateHours: toHours(hours.estimateHours),
          toDoHours: toHours(hours.toDoHours),
          actualHours: toHours(hours.actualHours),
        });
      }}
    >
      <Field label={subtask.subtaskCode} className="col-span-2 md:col-span-4">
        <input
          className={INPUT_CLASS}
          value={title}
          required
          maxLength={200}
          onChange={(event) => setTitle(event.target.value)}
        />
      </Field>
      <Field label="State" className="col-span-2 md:col-span-1">
        <select
          className={INPUT_CLASS}
          value={state}
          onChange={(event) => setState(event.target.value)}
        >
          {SUBTASK_STATES.map((value) => (
            <option key={value} value={value}>
              {value}
            </option>
          ))}
        </select>
      </Field>
      {HOUR_FIELDS.map((field) => (
        <Field key={field.key} label={field.label}>
          <input
            type="number"
            min="0"
            step="0.01"
            className={INPUT_CLASS}
            value={hours[field.key]}
            onChange={(event) =>
              setHours((current) => ({
                ...current,
                [field.key]: event.target.value,
              }))
            }
          />
        </Field>
      ))}
      <Field label="Due date">
        <input
          type="date"
          className={INPUT_CLASS}
          value={dueDate}
          onChange={(event) => setDueDate(event.target.value)}
        />
      </Field>
      <div className="col-span-2 flex justify-end gap-2 md:col-span-5">
        <button
          type="submit"
          disabled={busy}
          className="rounded-full bg-primary px-3 py-1.5 text-xs font-semibold text-on-primary disabled:opacity-60"
        >
          Save
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => onDelete(subtask)}
          className="rounded-full border border-outline-variant px-3 py-1.5 text-xs font-semibold text-error disabled:opacity-60"
        >
          Delete
        </button>
      </div>
    </form>
  );
};

const SubtaskPanel: React.FC<SubtaskPanelProps> = ({ taskId, onChanged }) => {
  const [subtasks, setSubtasks] = useState<Subtask[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [title, setTitle] = useState("");
  const [estimate, setEstimate] = useState("");

  const load = useCallback(
    () =>
      subtasksService
        .listForTask(taskId)
        .then(setSubtasks)
        .catch((loadError: Error) => setError(loadError.message))
        .finally(() => setIsLoading(false)),
    [taskId],
  );

  useEffect(() => {
    void load();
  }, [load]);

  const run = async (action: () => Promise<void>) => {
    setBusy(true);
    setError("");
    try {
      await action();
      await load();
      onChanged?.();
      return true;
    } catch (actionError) {
      setError((actionError as Error).message);
      return false;
    } finally {
      setBusy(false);
    }
  };

  const handleAdd = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const hours = toHours(estimate);
    // A new subtask has all of its estimate still to do.
    const added = await run(() =>
      subtasksService.create(taskId, {
        title,
        estimateHours: hours,
        toDoHours: hours,
      }),
    );
    if (added) {
      setTitle("");
      setEstimate("");
    }
  };

  const completed = subtasks.filter((item) => item.state === "Completed").length;

  return (
    <section className="space-y-3">
      <p className="text-[10px] font-black uppercase tracking-[0.3em] text-outline">
        Subtasks ({completed}/{subtasks.length} completed)
      </p>

      {error && (
        <p role="alert" className="rounded-xl bg-error-container p-3 text-sm text-error">
          {error}
        </p>
      )}

      {isLoading ? (
        <p className="text-sm text-on-surface-variant">Loading subtasks...</p>
      ) : (
        subtasks.map((subtask) => (
          <SubtaskRow
            // The values are part of the key so the row resets to what the server saved.
            key={JSON.stringify(subtask)}
            subtask={subtask}
            busy={busy}
            onSave={(next) => void run(() => subtasksService.update(next))}
            onDelete={(target) => {
              if (window.confirm(`Delete ${target.subtaskCode}?`)) {
                void run(() => subtasksService.remove(target.id));
              }
            }}
          />
        ))
      )}

      <form className="flex flex-wrap items-end gap-2" onSubmit={handleAdd}>
        <Field label="New subtask" className="min-w-48 flex-1">
          <input
            className={INPUT_CLASS}
            value={title}
            required
            maxLength={200}
            placeholder="Title"
            onChange={(event) => setTitle(event.target.value)}
          />
        </Field>
        <Field label="Estimate (h)" className="w-28">
          <input
            type="number"
            min="0"
            step="0.01"
            className={INPUT_CLASS}
            value={estimate}
            onChange={(event) => setEstimate(event.target.value)}
          />
        </Field>
        <button
          type="submit"
          disabled={busy}
          className="rounded-full bg-primary px-4 py-2 text-xs font-semibold text-on-primary disabled:opacity-60"
        >
          Add subtask
        </button>
      </form>
    </section>
  );
};

export default SubtaskPanel;
