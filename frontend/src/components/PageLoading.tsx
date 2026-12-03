import { Skeleton } from "@/components/ui/skeleton";

export function PageLoading() {
  return (
    <div
      role="status"
      aria-label="Loading"
      className="flex flex-col gap-3 py-4"
    >
      <Skeleton className="h-6 w-1/3" />
      <Skeleton className="h-24 w-full" />
    </div>
  );
}
