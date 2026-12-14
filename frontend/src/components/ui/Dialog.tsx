import { useEffect, useId, useRef } from 'react';
import type { ReactNode } from 'react';
import { X } from 'lucide-react';

interface DialogProps {
  open: boolean;
  title: string;
  description?: string;
  onOpenChange: (open: boolean) => void;
  children: ReactNode;
  className?: string;
  size?: 'md' | 'lg' | 'xl';
  closeLabel?: string;
}

export default function Dialog({
  open,
  title,
  description,
  onOpenChange,
  children,
  className = '',
  size = 'md',
  closeLabel = 'Đóng hộp thoại',
}: DialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const descriptionId = useId();
  const onOpenChangeRef = useRef(onOpenChange);

  useEffect(() => {
    onOpenChangeRef.current = onOpenChange;
  }, [onOpenChange]);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  }, [open]);

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      aria-describedby={description ? descriptionId : undefined}
      onCancel={(event) => {
        event.preventDefault();
        onOpenChangeRef.current(false);
      }}
      onClose={() => onOpenChangeRef.current(false)}
      onMouseDown={(event) => {
        if (event.target !== event.currentTarget) return;
        // Bấm vào thanh cuộn của chính dialog cũng có target === dialog (nằm trong bounding box),
        // nên chỉ đóng khi con trỏ thực sự nằm ngoài hộp thoại (vùng backdrop).
        const rect = event.currentTarget.getBoundingClientRect();
        const outside =
          event.clientX < rect.left ||
          event.clientX > rect.right ||
          event.clientY < rect.top ||
          event.clientY > rect.bottom;
        if (outside) onOpenChangeRef.current(false);
      }}
      className={`dialog-fit m-auto w-[calc(100%-2rem)] ${size === 'xl' ? 'max-w-6xl' : size === 'lg' ? 'max-w-3xl' : 'max-w-lg'} overflow-y-auto rounded-dialog border border-border bg-surface-raised p-0 text-foreground shadow-design-lg backdrop:bg-slate-950/50 ${className}`}
    >
      <div className="sticky top-0 z-10 flex items-start justify-between gap-4 border-b border-border bg-surface-raised p-4 sm:p-6">
        <div className="min-w-0">
          <h2 id={titleId} className="break-words text-lg font-semibold leading-tight">{title}</h2>
          {description && <p id={descriptionId} className="mt-1 text-sm text-muted">{description}</p>}
        </div>
        <button
          type="button"
          onClick={() => onOpenChangeRef.current(false)}
          aria-label={closeLabel}
          className="-m-1 flex h-10 w-10 shrink-0 items-center justify-center rounded-control text-muted hover:bg-surface hover:text-foreground"
        >
          <X size={18} aria-hidden="true" />
        </button>
      </div>
      <div className="p-4 sm:p-6">{children}</div>
    </dialog>
  );
}
