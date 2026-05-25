# Sistema de Autenticación de Próxima Generación en .NET

Este proyecto es un sistema de autenticacion que permite el inicio de sesion utilizand datos biometrics.

Permite:

- Elegir desde la página principal entre registrar una passkey o iniciar sesión.
- Registrar una passkey para un usuario.
- Iniciar sesión con passkey.
- Redirigir a una página de bienvenida cuando el login es correcto.
- Usar autenticadores de plataforma, como Windows Hello, PIN, huella o biometría.
- Usar llaves físicas FIDO2, como una security key USB/NFC compatible.
- Comparar de forma conceptual la resistencia frente a phishing contra TOTP tradicional.


---

## Stack utilizado

- .NET 8
- ASP.NET Core Web API
- Fido2NetLib / Fido2.AspNet
- HTML, CSS y JavaScript puro
- WebAuthn API del navegador
- Almacenamiento en memoria para el prototipo

---


## Requisitos

- .NET SDK 8 o superior.
- Navegador moderno compatible con WebAuthn.
- Windows Hello, biometría, PIN del sistema o llave física FIDO2.
- 
---

## Instalación y ejecución

Desde la carpeta del proyecto:

```bash
dotnet restore
dotnet run
```

Luego abre:

```text
http://localhost:5062
```


## Endpoints principales

### Registro

```http
POST /api/passkeys/register/options
POST /api/passkeys/register/verify
```

El primer endpoint genera el challenge y las opciones de creación de credencial.
El segundo valida la respuesta del autenticador y guarda la clave pública.

### Login

```http
POST /api/passkeys/login/options
POST /api/passkeys/login/verify
```

El primer endpoint genera el challenge de autenticación.
El segundo valida la firma generada por la passkey y guarda el usuario autenticado en sesión.

### Sesión

```http
GET /api/passkeys/session
POST /api/passkeys/logout
```

`/session` permite que la página de bienvenida confirme si existe una sesión activa.
`/logout` elimina la sesión del usuario.

---

## Prueba rápida

1. Ejecuta `dotnet run`.
2. Abre `http://localhost:5062`.
3. Escribe un usuario, por ejemplo `juan`.
4. Selecciona `Biometría/PIN del dispositivo` o `Automático`.
5. Presiona **Registrar**.
6. Autoriza con Windows Hello, PIN, huella o llave FIDO2.
7. La interfaz cambia automáticamente al formulario de login.
8. Presiona **Ingresar**.
9. Si la validación es correcta, la aplicación te envía a `/bienvenido.html`.

---

## Limitaciones

No incluye:

- Base de datos persistente.
- Recuperación de cuenta.
- Gestión de múltiples passkeys por usuario desde UI.
- Simulación ofensiva AiTM real.