import type { Empleado } from './api/empleados';
import { fechaLegible, telefonoLegible } from './texto';

interface Props {
  readonly empleados: readonly Empleado[];
  readonly alEditar: (empleado: Empleado) => void;
  readonly alEliminar: (empleado: Empleado) => void;
}

/** Los empleados, uno por fila. En un celular, cada fila se acomoda como una tarjeta (ver estilos.css). */
export function TablaEmpleados({ empleados, alEditar, alEliminar }: Props) {
  return (
    <table className="empleados">
      <thead>
        <tr>
          <th scope="col">Nombre</th>
          <th scope="col">Teléfono</th>
          <th scope="col">Puesto</th>
          <th scope="col">Ingreso</th>
          <th scope="col">Acciones</th>
        </tr>
      </thead>
      <tbody>
        {empleados.map((empleado) => (
          <tr key={empleado.id}>
            <th scope="row">{empleado.nombre}</th>
            <td className="cifras" data-dato="Teléfono">
              {telefonoLegible(empleado.telefono)}
            </td>
            <td data-dato="Puesto">{empleado.puesto}</td>
            <td className="cifras" data-dato="Ingreso">
              <time dateTime={empleado.fechaIngreso}>{fechaLegible(empleado.fechaIngreso)}</time>
            </td>
            <td className="acciones">
              <button type="button" aria-label={`Editar a ${empleado.nombre}`} onClick={() => alEditar(empleado)}>
                Editar
              </button>
              <button
                type="button"
                className="peligro"
                aria-label={`Eliminar a ${empleado.nombre}`}
                onClick={() => alEliminar(empleado)}
              >
                Eliminar
              </button>
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
