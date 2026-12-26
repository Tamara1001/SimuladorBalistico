# Simulador Balístico 3D

Simulador balístico interactivo desarrollado en Unity. Permite configurar parámetros físicos en tiempo real, proyectar trayectorias analíticas, resolver la simulación física de proyectiles e impactos contra estructuras destructibles de cuerpos rígidos, y guardar los resultados en la nube mediante Unity Gaming Services (UGS) o exportarlos a CSV.

> **Jugar en el navegador:** https://tamara1001.itch.io/simuladorbalistico

> **Video de demostración:** https://youtu.be/swQaoImI_dY

## De un vistazo
- **Aspecto:** una estación de pruebas ilustrada en medio de un salar que se puede recorrer entero (islas de cactus, laguna, cementerio de trenes, molinos), con sombreado toon, contornos de pantalla completa y cielo y suelo propios. Los shaders están escritos en HLSL para URP.
- **Qué es:** un simulador balístico 3D interactivo hecho en Unity, con física analítica y simulada, estructuras destructibles y persistencia en la nube.
- **Alcance:** 49 scripts de C# (unas 7.800 líneas) y una escena principal. Fue un proyecto de la Universidad.
- **Arquitectura:** MVC desacoplado por eventos de C# y patrón Repository para la persistencia. Cada decisión está documentada como ADR al final de este README.
- **Backend:** Unity Gaming Services (autenticación anónima y Cloud Save), con exportación a CSV, que en la versión web se descarga desde el navegador.
- **Calidad:** el cálculo físico está aislado en una clase pura, con tests unitarios NUnit en el Test Runner.

---

## Guía de Uso

1. **Tiro:** en la columna izquierda se ajustan el ángulo y la velocidad con reglas graduadas, botones o escribiendo el valor.
2. **Proyectil, Cajas y Entorno:** secciones desplegables con la munición (preajustes, masa y radio), la pared de cajas (filas, columnas, capas, tamaño, masa y distancia), la gravedad, la velocidad del tiempo y la cámara lenta del impacto. Al cambiar el proyectil se lo ve a escala junto a un objeto conocido.
3. **Perfil del tiro:** la franja inferior dibuja en metros la trayectoria prevista y el tiro anterior, y anticipa si el tiro acierta, queda corto o pasa la pared, y con cuánta fuerza pega. Se puede plegar.
4. **Disparo:** durante el vuelo se ven el tiempo, la distancia, la altura y la velocidad en vivo, junto con la cámara que sigue a la bala. Se puede pausar y avanzar de a un paso de física.
5. **Resultado:** al terminar, una tabla compara el tiro con el anterior.
6. **Lote:** prueba un rango de ángulos, de velocidades o de los dos (hasta 200 disparos) a 20x. Un mapa de color muestra qué tiros movieron más cajas, y con un clic se elige cualquiera para usarlo.
7. **Desafíos:** seis objetivos para practicar, cuyo avance queda guardado.
8. **Nube:** guarda y recupera los parámetros, y muestra el historial de disparos de la sesión o de la nube.
9. **Exportar CSV:** genera un archivo con todos los disparos de la sesión.

---

## Controles de Navegación

La cámara se mueve libremente, también durante el vuelo y en pausa:
- **Arrastrar la escena (con cualquier botón):** Mirar alrededor. Un clic en la escena también le devuelve el teclado a la cámara.
- **W, A, S, D:** Traslación hacia adelante, atrás, izquierda y derecha.
- **Q / E:** Desplazamiento vertical (descenso / ascenso).
- **Rueda del Ratón:** Control de zoom.
- **Shift:** Desplazamiento rápido.
- **Espacio / P / R / M:** Disparar, pausar o reanudar, reiniciar, y prender o apagar la música.

---

## Requisitos Técnicos

- **Versión de Unity:** 6000.3 (URP 17).
- **Servicios:** Unity Gaming Services (paquetes `com.unity.services.core`, `com.unity.services.authentication`, `com.unity.services.cloudsave`).
- **Compatibilidad de Input:** Input System de Unity.

---

## Arquitectura de Software y Atributos de Calidad

El sistema implementa el patrón arquitectónico **Model-View-Controller (MVC)** desacoplado mediante eventos de C#, junto con el patrón **Repository** para la capa de persistencia de datos.

### Atributos de Calidad (Requisitos No Funcionales)

1. **Rendimiento (Performance):**
   - Estabilidad física mediante congelamiento de restricciones (`RigidbodyConstraints.FreezeAll`) en reposo para evitar cálculos innecesarios de microdesplazamiento en estructuras masivas, liberándose de forma reactiva (`UnfreezeAll`) al primer impacto.
   - Las cajas se reutilizan entre tiros (*pooling*) y hay un tope de 500 en la web y 1.500 en el resto.
   - En cada paso de física la bala revisa el tramo que está por recorrer (`SphereCast`), así no atraviesa ninguna caja ni siquiera a 500 m/s.
2. **Modificabilidad y Desacoplamiento:**
   - La vista (`SidePanelUI`) no interactúa de forma directa con el modelo de dominio (`BallisticParameters`), sino a través de la API pública del controlador (`SimulationManager`).
   - El subsistema de persistencia abstrae el proveedor de datos mediante la interfaz base `SimulationRepository`. Esto permite sustituir Unity Gaming Services por Firebase, AWS o almacenamiento en disco sin alterar la lógica de simulación.
3. **Testabilidad (Testability):**
   - El cálculo físico analítico se encuentra aislado en la clase pura `BulletPhysics.cs`, desacoplada del ciclo de vida de Unity (`MonoBehaviour`).
   - Cobertura de pruebas unitarias automatizadas con NUnit bajo el Unity Test Runner.
4. **Trazabilidad y Auditoría:**
   - Persistencia remota en la nube por cada disparo completado.
   - Registro en memoria de la sesión y exportación a formato CSV delimitado por punto y coma con codificación UTF-8 con BOM.

---

## Persistencia con Unity Gaming Services (UGS)

El proyecto integra los servicios de backend de **Unity Gaming Services (Cloud Save y Authentication)** para la gestión de datos persistentes:

- **Autenticación Anónima:** Al iniciar la aplicación, `UgsInitializer` inicializa los servicios del SDK de Unity y autentica la sesión del cliente de manera transparente mediante `AuthenticationService.Instance.SignInAnonymouslyAsync()`.
- **Persistencia de Parámetros de Estado:** Permite almacenar y recuperar los parámetros de la simulación activa (`angle`, `force`, `mass`, `gravity` y esquema versionado en JSON).
- **Registro Automático de Historial por Disparo:** Cada vez que un disparo concluye o colisiona, se serializa un registro (`SimulationRecord`) y se persiste de manera asincrónica e independiente en Cloud Save:
  - Ángulo de tiro.
  - Fuerza / Velocidad inicial aplicada.
  - Masa del proyectil.
  - Resultado del impacto (acierto o fallo junto con la distancia horizontal alcanzada).
  - Cantidad de cajas/objetos afectados por el choque.
- **Estrategia de Claves Individuales:** Cada ejecución genera una clave única con el prefijo `simulation_<GUID>`, asegurando que los nuevos resultados no sobrescriban registros previos.
- **Consulta de Historial:** A través del botón **Historial**, el cliente ejecuta una consulta asincrónica (`LoadAllAsync`), filtra los registros con el prefijo correspondiente, los deserializa y los presenta en un panel modal con interfaz desplazable, imprimiendo además el reporte consolidado en la consola de Unity.

---

## Pruebas Unitarias (Unit Testing)

Ubicadas en `Assets/_Project/Scripts/Editor/Tests/BulletPhysicsTests.cs`, ejecutables desde el entorno Unity Test Runner (`Window > General > Test Runner`):

- `MaxRange_At45Degrees_ReturnsTheoreticalMaximum`: Comprueba que el alcance máximo horizontal a 45 grados concuerde teóricamente con la fórmula (v0^2 / g).
- `MaxHeight_At90Degrees_ReturnsCorrectPeak`: Valida la altura máxima vertical alcanzada a 90 grados.
- `Position_AtTimeToApex_YEqualsOriginPlusMaxHeight`: Comprueba la posición vectorial exacta en el vértice superior de la parábola.
- `Speed_AtApex_EqualsHorizontalVelocityComponent`: Verifica que la componente vertical de velocidad sea nula en el punto más alto del recorrido.
- `TotalFlightTime_ReturnsDoubleOfTimeToApex`: Valida la simetría del tiempo total de vuelo en superficie nivelada.
- `FlightTimeToGround_*` y `ComputeTrajectoryPoints_EndsOnTheGround_WhenMuzzleIsRaised`: Comprueban el tiempo de vuelo y la trayectoria prevista cuando el cañón está elevado.
- `CountSteps_*` y `TargetGrid_ClampToLimit_NeverExceedsMaximum`: Verifican la cantidad de disparos de un lote y el tope de cajas.

---

## Registros de Decisiones Arquitectónicas (ADRs)

- **ADR-01: Patrón MVC con Comunicación por Eventos**
  - *Contexto:* Se requiere evitar dependencias cíclicas entre la interfaz de usuario y la simulación física.
  - *Decisión:* Desacoplar la vista del controlador mediante eventos C# (`Action<ShotData>`, `Action<int>`).
  - *Consecuencia:* La interfaz puede modificarse o reemplazarse sin afectar la lógica de negocio.

- **ADR-02: Manejo de Estabilidad en Estructuras Rígidas**
  - *Contexto:* Estructuras con gran cantidad de cuerpos rígidos o torres elevadas sufrían inestabilidades acumulativas por tolerancias numéricas del motor de físicas.
  - *Decisión:* Mantener los bloques en reposo con restricciones congeladas (`FreezeAll`) y desinhibirlos reactivamente en el momento del impacto (`UnfreezeAll`).
  - *Consecuencia:* Estabilidad estática absoluta en la etapa de configuración y comportamiento destructible dinámico al colisionar.

- **ADR-03: Abstracción de Persistencia mediante el Patrón Repository**
  - *Contexto:* La aplicación debe soportar persistencia remota en UGS sin acoplar la lógica central al SDK del proveedor.
  - *Decisión:* Definir la clase abstracta `SimulationRepository` como contrato intermediario entre el controlador y la implementación concreta `UgsSimulationRepository`.
  - *Consecuencia:* Permite intercambiar el backend (por ejemplo, hacia Firebase o almacenamiento local) sin modificar el simulador ni la interfaz.

- **ADR-04: Estrategia de Claves para Historial en Cloud Save**
  - *Contexto:* Necesidad de registrar múltiples disparos independientes sin sobrescribir las claves de configuración del usuario.
  - *Decisión:* Asignar identificadores únicos a cada registro con prefijo común (`simulation_<GUID>`) y recuperarlos mediante filtrado con `LoadAllAsync()`.
  - *Consecuencia:* Trazabilidad completa de simulaciones pasadas cumpliendo con los buenas prácticas de diseño de persistencia.

- **ADR-05: Exportación a CSV**
  - *Contexto:* Permitir la auditoría y análisis de datos fuera del entorno de Unity.
  - *Decisión:* Registrar la sesión en memoria y exportarla a CSV delimitado por punto y coma, con codificación UTF-8 con BOM. En WebGL el archivo se entrega como descarga del navegador.
  - *Consecuencia:* Compatibilidad directa con Microsoft Excel y otras herramientas. Los datos que deben sobrevivir a la sesión se guardan en Cloud Save.

- **ADR-06: Impacto por cantidad de movimiento**
  - *Contexto:* El impulso artificial aplicado a cada caja y un collider agrandado hacían que el resultado no dependiera de la masa ni del radio elegidos.
  - *Decisión:* Usar el radio real en el collider, agrandar solo el modelo visible de la bala y calcular el choque con conservación de la cantidad de movimiento. El derrumbe lo resuelve PhysX.
  - *Consecuencia:* La masa, el radio y la velocidad cambian de verdad el daño a la pared.

- **ADR-07: La vista por estados**
  - *Contexto:* La interfaz muestra cosas distintas al preparar, volar y terminar un tiro.
  - *Decisión:* Publicar el estado de la simulación como una clase en la raíz de la interfaz y resolver con USS qué se muestra.
  - *Consecuencia:* Rediseñar una pantalla no obliga a tocar la lógica.

---

## Créditos

- Música y sonidos: generados por código con `Audio/sintetizar.py`.
- Tipografía: [B612](https://github.com/polarsys/b612), con licencia SIL Open Font License 1.1.

---

## Demostración

Enlace al video demostrativo: https://youtu.be/swQaoImI_dY
