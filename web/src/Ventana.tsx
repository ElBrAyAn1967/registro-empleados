import { type ReactNode, useId, useLayoutEffect, useRef } from 'react';

interface Props {
  readonly titulo: string;
  /** La persona pidió cerrar con Escape. Quien la usa decide si se cierra. */
  readonly alPedirCerrar: () => void;
  readonly children: ReactNode;
}

/**
 * Una ventana sobre la página. El navegador se encarga de lo difícil: el teclado no se sale de ella y, al cerrarse,
 * vuelve al botón que la abrió.
 */
export function Ventana({ titulo, alPedirCerrar, children }: Props) {
  const ventana = useRef<HTMLDialogElement>(null);
  const idTitulo = useId();

  useLayoutEffect(() => {
    const elemento = ventana.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  return (
    <dialog
      ref={ventana}
      aria-labelledby={idTitulo}
      onCancel={(evento) => {
        evento.preventDefault();
        alPedirCerrar();
      }}
      // Con dos Escape seguidos, el navegador la cierra sin preguntar. Se vuelve a abrir para no perder lo escrito.
      onClose={({ currentTarget }) => {
        if (currentTarget.isConnected && !currentTarget.open) {
          currentTarget.showModal();
          alPedirCerrar();
        }
      }}
    >
      <h2 id={idTitulo}>{titulo}</h2>
      {children}
    </dialog>
  );
}
