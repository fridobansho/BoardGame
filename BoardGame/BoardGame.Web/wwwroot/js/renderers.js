// ============================================================================
// Game Board Renderers (Plugin-Dispatched)
// ============================================================================

import { getGamePlugin } from './game-registry.js';

export function createBoardRenderer(ctx) {
  function renderBoard(session) {
    ctx.renderBoard = renderBoard;
    ctx.boardContainer.innerHTML = '';
    ctx.boardContainer.className = `board-container ${session.gameType}-mode` + (ctx.isSpectator ? ' spectator-mode' : '');

    if (session.mode === 'ai-vs-ai' && session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null) {
      const aiBar = document.createElement('div');
      aiBar.className = 'ai-exhibition-bar';

      const btnPause = document.createElement('button');
      btnPause.type = 'button';
      btnPause.className = 'btn btn-xs btn-secondary';
      btnPause.textContent = ctx.aiExhibitionPaused ? '▶ Resume AI' : '⏸ Pause AI';
      btnPause.addEventListener('click', () => {
        ctx.aiExhibitionPaused = !ctx.aiExhibitionPaused;
        ctx.syncAiExhibitionLoop(session);
        renderBoard(session);
      });

      const btnStep = document.createElement('button');
      btnStep.type = 'button';
      btnStep.className = 'btn btn-xs btn-primary';
      btnStep.textContent = '⏭ Step Move';
      btnStep.addEventListener('click', () => ctx.stepAiExhibition(session.id));

      aiBar.appendChild(btnPause);
      aiBar.appendChild(btnStep);
      ctx.boardContainer.appendChild(aiBar);
    }

    const plugin = getGamePlugin(session.gameType);
    plugin.render(session, ctx);
  }

  return { renderBoard };
}
