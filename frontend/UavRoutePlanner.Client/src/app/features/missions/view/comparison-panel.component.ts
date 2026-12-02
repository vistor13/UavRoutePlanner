import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouteComparison, RouteResult } from '../../../core/models';
import { formatDuration } from '../../../core/util/format';

@Component({
  selector: 'app-comparison-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let c = comparison();
    <section class="card">
      <h2>Planning with and without wind</h2>
      <p class="hint">Both routes are flown in the same wind.</p>
      <div class="grid two">
        <div>
          <h3>Planned with wind</h3>
          <p>{{ c.withWind.visitedObjectsCount }} of {{ c.withWind.totalObjectsCount }} objects</p>
          <p>{{ duration(c.withWind.totalTimeS) }}</p>
          <button type="button" (click)="selected.emit(c.withWind)">Show on map</button>
        </div>
        <div>
          <h3>Planned without wind</h3>
          <p>{{ c.noWind.visitedObjectsCount }} of {{ c.noWind.totalObjectsCount }} objects</p>
          <p>{{ duration(c.noWind.totalTimeS) }}</p>
          <button type="button" (click)="selected.emit(c.noWind)">Show on map</button>
        </div>
      </div>
      @if (c.noWindPlanExceedsLimit) {
        <p class="warning">
          Without wind the route was planned for {{ c.noWindPlannedObjectsCount }} objects, but in this wind the flight
          would take longer than the time limit, so only {{ c.noWind.visitedObjectsCount }} can be reached.
        </p>
      }
      <p class="summary">
        Objects lost when wind is ignored: <strong>{{ c.objectsLostWhenWindIgnored }}</strong>.
      </p>
    </section>
  `
})
export class ComparisonPanelComponent {
  readonly comparison = input.required<RouteComparison>();
  readonly selected = output<RouteResult>();

  protected readonly duration = formatDuration;
}
