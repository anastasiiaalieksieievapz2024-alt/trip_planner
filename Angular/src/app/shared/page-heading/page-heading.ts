import { Component, input } from '@angular/core';

@Component({
  selector: 'app-page-heading',
  templateUrl: './page-heading.html',
})
export class PageHeading {
  readonly title = input.required<string>();
}
