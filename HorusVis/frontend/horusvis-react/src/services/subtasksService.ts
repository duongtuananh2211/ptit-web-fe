import { authService } from "./authService";

const API_BASE_URL = "http://localhost:5049";

export const SUBTASK_STATES = ["Todo", "Defined", "InProgress", "Completed"];

export interface Subtask {
  id: string;
  subtaskCode: string;
  title: string;
  description: string | null;
  state: string;
  ownerUserId: string | null;
  estimateHours: number;
  toDoHours: number;
  actualHours: number;
  dueDate: string | null;
}

export interface NewSubtask {
  title: string;
  estimateHours: number;
  toDoHours: number;
}

const request = async (path: string, method: string, body?: unknown) => {
  const token = authService.getToken();
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method,
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(body ? { "Content-Type": "application/json" } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    const error = await response.json().catch(() => ({}));
    throw new Error(
      error.detail || error.title || `Request failed with status ${response.status}`,
    );
  }

  return response;
};

const taskPath = (taskId: string) =>
  `/api/tasks/${encodeURIComponent(taskId)}/subtasks`;
const subtaskPath = (subtaskId: string) =>
  `/api/subtasks/${encodeURIComponent(subtaskId)}`;

export const subtasksService = {
  async listForTask(taskId: string): Promise<Subtask[]> {
    return (await request(taskPath(taskId), "GET")).json();
  },

  async create(taskId: string, data: NewSubtask): Promise<void> {
    await request(taskPath(taskId), "POST", data);
  },

  async update(subtask: Subtask): Promise<void> {
    await request(subtaskPath(subtask.id), "PUT", subtask);
  },

  async remove(subtaskId: string): Promise<void> {
    await request(subtaskPath(subtaskId), "DELETE");
  },
};
