# Separador de Ícones

Organiza o ambiente de trabalho do Windows 11 em caixas com blur: Música, Navegador, Jogos, Ficheiros, Programas e Pastas.

Os ficheiros não saem do sítio. A app esconde os ícones normais enquanto está aberta e volta a mostrá-los quando sai.

## Instalar

```powershell
powershell -ExecutionPolicy Bypass -File compilar.ps1
.\SeparadorIcons.exe
```

Usa o compilador que já vem com o Windows.

## Usar

- Arrasta um ícone para outra caixa, ou para outro lugar na mesma.
- Arrasta o título para mover a caixa; ela alinha com as vizinhas.
- Arrasta o canto inferior direito para mudar o tamanho.
- Duplo clique no título muda o nome. O botão direito tem o resto.
- O leitor de música mostra e controla o que estiver a tocar (TIDAL, Spotify, navegador...). Clica na barra para saltar e puxa o canto para o aumentar. Se ficar mais alto do que largo, a capa passa para cima.
- No ícone junto ao relógio: nova caixa, leitor de música, bordas, bloquear posições, alinhar em grelha, iniciar com o Windows e sair.

Largar numa caixa um ficheiro de outra pasta move-o para o ambiente de trabalho (ou copia-o, se vier de outro disco ou com Ctrl).

A organização fica em `caixas.json`, ao lado da app. Se a app for fechada à força e os ícones não voltarem, corre `SeparadorIcons.exe --sair`.
