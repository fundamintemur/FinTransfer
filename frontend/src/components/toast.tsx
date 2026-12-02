import { useEffect, useState, type ReactNode } from "react";

export type Toast = { id: number; tone: "ok" | "err"; text: string };

type Listener = (toast: Toast) => void;

let listener: Listener | null = null;
let nextId = 1;

export function publishToast(tone: Toast["tone"], text: string) {
  listener?.({ id: nextId++, tone, text });
}

export function ToastHost({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);

  useEffect(() => {
    listener = (toast) => {
      setToasts((current) => [...current, toast].slice(-4));
      window.setTimeout(() => {
        setToasts((current) => current.filter((item) => item.id !== toast.id));
      }, 4200);
    };
    return () => {
      listener = null;
    };
  }, []);

  return (
    <>
      {children}
      <div className="pointer-events-none fixed right-4 bottom-4 z-50 flex w-[min(22rem,calc(100vw-2rem))] flex-col gap-2">
        {toasts.map((toast) => (
          <div
            key={toast.id}
            className={`pointer-events-auto rounded-2xl border px-4 py-3 text-sm shadow-lg ${
              toast.tone === "ok"
                ? "border-pine/20 bg-pine-soft text-pine"
                : "border-rose/20 bg-rose-soft text-rose"
            }`}
          >
            {toast.text}
          </div>
        ))}
      </div>
    </>
  );
}
