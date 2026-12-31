import { useRef, useState } from 'react';
import { type Empleado, eliminar, type Falla } from './api/empleados';
import { telefonoLegible } from './texto';
import { Ventana } from './Ventana';

interface Props {
  readonly empleado: Empleado;
  readonly alEliminar: (empleado: Empleado) => void;
  readonly alCerrar: () => void;
  /** Se supo que la lista de la pantalla ya no es la del servidor. */
  readonly alQuedarAtras: () => void;
}

/** Pregunta antes de eliminar, con los datos de la persona para no confundirla con otra. */
export function ConfirmarEliminar({ empleado, alEliminar, alCerrar, alQuedarAtras }: Props) {
  const [visto, setVisto] = useState(empleado);
  const [falla, setFalla] = useState<Falla | null>(null);
  const [eliminando, setEliminando] = useState(false);
  const espera = useRef<AbortController>(null);

  async function confirmar() {
    espera.current = new AbortController();
    setFalla(null);
    setEliminando(true);
    const resultado = await eliminar(visto, espera.current.signal);
    setEliminando(false);

    if (resultado.bien) {
      alEliminar(visto);
      return;
    }

    setFalla(resultado.falla);
    if (resultado.falla.tipo === 'cambioAntes') {
      setVisto(resultado.falla.actual);
    }
    if (resultado.falla.tipo !== 'pasajera') {
      alQuedarAtras();
    }
  }

  function salir() {
    if (eliminando) {
      espera.current?.abort();
    } else {
      alCerrar();
    }
  }

  return (
    <Ventana titulo={`¿Eliminar a ${visto.nombre}?`} alPedirCerrar={salir}>
      <p>
        {visto.puesto} · {telefonoLegible(visto.telefono)}
      </p>
      <p>Se borra de forma definitiva y no se puede deshacer.</p>
      {falla && (
        <p role="alert" className="aviso mal">
          {falla.mensaje}
          {falla.tipo === 'cambioAntes' && ' Arriba están sus datos actuales.'}
        </p>
      )}
      <div className="botones">
        <button type="button" onClick={salir}>
          {eliminando ? 'Dejar de esperar' : falla?.tipo === 'noExiste' ? 'Cerrar' : 'Cancelar'}
        </button>
        {falla?.tipo !== 'noExiste' && (
          <button type="button" className="principal peligro" onClick={() => void confirmar()} disabled={eliminando}>
            {eliminando ? 'Eliminando…' : 'Eliminar'}
          </button>
        )}
      </div>
    </Ventana>
  );
}
