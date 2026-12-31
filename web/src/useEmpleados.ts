import { useCallback, useEffect, useRef, useState } from 'react';
import { type Empleado, listar } from './api/empleados';

interface Lista {
  /** `null` hasta que el servidor conteste la primera vez: no es lo mismo que una lista vacía. */
  readonly empleados: readonly Empleado[] | null;
  /** Por qué falló la última lectura. Si también hay `empleados`, son los de antes y pueden no estar al día. */
  readonly falla: string | null;
  readonly cargando: boolean;
}

const orden = new Intl.Collator('es-MX');

/** La lista como la tiene el servidor. Después de cada cambio se vuelve a leer; aquí no se calcula cómo debió quedar. */
export function useEmpleados(): Lista & { recargar: () => Promise<void> } {
  const [lista, setLista] = useState<Lista>({ empleados: null, falla: null, cargando: true });
  const lectura = useRef<AbortController>(null);

  const recargar = useCallback(async () => {
    lectura.current?.abort();
    const esta = new AbortController();
    lectura.current = esta;
    setLista((antes) => ({ ...antes, cargando: true }));

    const resultado = await listar(esta.signal);

    // Otra lectura más nueva la sustituyó, o la pantalla se cerró.
    if (esta.signal.aborted) {
      return;
    }

    setLista((antes) =>
      resultado.bien
        ? {
            empleados: resultado.valor.toSorted((a, b) => orden.compare(a.nombre, b.nombre) || a.id - b.id),
            falla: null,
            cargando: false,
          }
        : { ...antes, falla: resultado.falla.mensaje, cargando: false },
    );
  }, []);

  useEffect(() => {
    void recargar();
    return () => lectura.current?.abort();
  }, [recargar]);

  return { ...lista, recargar };
}
