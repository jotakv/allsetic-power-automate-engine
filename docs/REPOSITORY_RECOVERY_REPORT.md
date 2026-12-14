# Recuperación del repositorio

El 14 de diciembre de 2026 se comprobó master en ambos repositorios. El destino tenía f04422ea01d037c4f7990854a22384dffe07e4c9 y el origen de referencia 3f7578d1518be8fd48d0318ee70eed673165a49e. El origen se consultó en modo lectura. La revisión de arquitectura está en [la auditoría base](BASE_REPOSITORY_AUDIT.md).

El ZIP adjunto y la copia de trabajo empaquetada tenían el mismo SHA-256, 581a550a7a74afe8b409d822476fb9e9dbfd64135c8a40d4fbe7f8580b01221b. git bundle verify confirmó historia completa. El checkout local limpio de feature/solution-cloud-flows ya apuntaba a 638d088e539d251cd4a38f8acc1a95849a2d8b41, hijo del commit inicial. Se creó fix/round-1-engine-stabilization y se publicó el árbol completo mediante la API Git de GitHub.

La API generó 40e916a8657e383a2c3709b07c124ce71c48d313 con el mismo padre y los mismos 25 archivos. El árbol de ambos commits es b994468745889e8e5fb1eb630cfdf72af9017607. El cambio de SHA del commit se debe a los metadatos de publicación. Los commits siguientes usan actualización de referencia con SHA esperado y sin force. [PR abierta](https://github.com/jotakv/allsetic-power-automate-engine/pull/1). Revisar las bajas de archivos de la plantilla antes de fusionar.
