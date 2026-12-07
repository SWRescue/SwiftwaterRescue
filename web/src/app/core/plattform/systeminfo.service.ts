import { Injectable, inject } from '@angular/core';
import { Api } from '../api/generiert/api';
import { systeminfoAbfragen } from '../api/generiert/fn/plattform/systeminfo-abfragen';
import { SysteminfoDto } from '../api/generiert/models/systeminfo-dto';

/** Zugriff auf die Systeminfo der API (Modul Plattform). */
@Injectable({ providedIn: 'root' })
export class SysteminfoService {
  private readonly api = inject(Api);

  abfragen(): Promise<SysteminfoDto> {
    return this.api.invoke(systeminfoAbfragen);
  }
}
