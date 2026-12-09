// Only a description of the failure is kept: an id waits here until the end of the task.
export type FailedId = {
  id: number;
  reason: string;
}
