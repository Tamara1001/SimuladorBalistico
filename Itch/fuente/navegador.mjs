// Abre Chrome sin ventana con playwright-core. PLAYWRIGHT indica la carpeta de un proyecto que lo tenga instalado.
import { createRequire } from 'node:module';
const desde = process.env.PLAYWRIGHT ?? 'D:/Archivos/Unity/ModelosEmpresas/Herramientas/trailers/motor';
export const abrir = opciones => createRequire(desde + '/').call(null, 'playwright-core').chromium.launch({ channel: 'chrome', headless: true, ...opciones });
