#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]
mod backend;
mod dpapi;
mod model;
mod update;

use backend::Backend;
use model::{Cmd, Kind, Model, Phase};
use std::time::Duration;

const FORM_BG: egui::Color32 = egui::Color32::from_rgb(199, 232, 255);
const CARD_BG: egui::Color32 = egui::Color32::from_rgb(242, 249, 252);
const BORDER: egui::Color32 = egui::Color32::from_rgb(166, 222, 248);
const FIELD_BORDER: egui::Color32 = egui::Color32::from_rgb(131, 209, 255);
const TEXT: egui::Color32 = egui::Color32::from_rgb(7, 73, 103);
const MUTED: egui::Color32 = egui::Color32::from_rgb(63, 108, 135);
const ACCENT: egui::Color32 = egui::Color32::from_rgb(0, 128, 200);
const SECONDARY: egui::Color32 = egui::Color32::from_rgb(245, 251, 255);
const SUCCESS: egui::Color32 = egui::Color32::from_rgb(34, 139, 34);
const ERROR: egui::Color32 = egui::Color32::from_rgb(178, 34, 34);
const LINK: egui::Color32 = egui::Color32::from_rgb(37, 99, 235);
const LOG_BG: egui::Color32 = egui::Color32::from_rgb(250, 251, 252);

const ICON_CODE: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_input_code.svg");
const ICON_WLAN: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_wlan.svg");
const ICON_EMAIL: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_email.svg");
const ICON_LOCK: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_lock.svg");
const ICON_REFRESH: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_refresh.svg");
const ICON_SHARE: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_share.svg");
const ICON_LOG: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_normal_white_grid_log.svg");

struct Inputs {
    code: String,
    name: String,
    port: Option<u16>,
    reveal: bool,
}

struct App {
    update: update::Update,
    backend: Backend,
    inputs: Inputs,
    clipboard: Option<arboard::Clipboard>,
    expanded: bool,
}

impl App {
    fn new(cc: &eframe::CreationContext<'_>) -> Self {
        install_fonts(&cc.egui_ctx);
        egui_extras::install_image_loaders(&cc.egui_ctx);
        cc.egui_ctx.set_style(app_style());

        let base_dir = std::env::current_exe()
            .ok()
            .and_then(|path| path.parent().map(|parent| parent.to_path_buf()))
            .unwrap_or_default();

        Self {
            update: update::Update::new(),
            backend: Backend::start(base_dir),
            inputs: Inputs {
                code: String::new(),
                name: String::new(),
                port: None,
                reveal: false,
            },
            clipboard: arboard::Clipboard::new().ok(),
            expanded: false,
        }
    }
}

impl Drop for App {
    fn drop(&mut self) {
        self.backend.stop();
    }
}

impl eframe::App for App {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        ctx.request_repaint_after(Duration::from_millis(200));

        let snapshot = match self.backend.shared().lock() {
            Ok(model) => model.clone(),
            Err(_) => Model::default(),
        };

        let ready = snapshot.phase == Phase::Ready;
        if ready != self.expanded {
            self.expanded = ready;
            let w = ctx.screen_rect().width();
            ctx.send_viewport_cmd(egui::ViewportCommand::InnerSize(egui::vec2(
                w, if ready { 530.0 } else { 302.0 },
            )));
        }
        if self.update.poll() {
            ctx.send_viewport_cmd(egui::ViewportCommand::Close);
            return;
        }
        title_bar(ctx, &mut self.update, matches!(snapshot.phase, Phase::Idle | Phase::Error));
        egui::CentralPanel::default()
            .frame(
                egui::Frame::none()
                    .fill(FORM_BG)
                    .inner_margin(egui::Margin::same(14.0)),
            )
            .show(ctx, |ui| {
                let rect = ui.max_rect().expand(14.0);
                let mut bg = egui::Mesh::default();
                for (p, c) in [
                    (rect.left_top(), [192, 225, 255]),
                    (rect.right_top(), [142, 224, 244]),
                    (rect.right_bottom(), [223, 243, 255]),
                    (rect.left_bottom(), [161, 211, 255]),
                ] {
                    bg.colored_vertex(p, egui::Color32::from_rgb(c[0], c[1], c[2]));
                }
                bg.add_triangle(0, 1, 2);
                bg.add_triangle(0, 2, 3);
                ui.painter().add(bg);
                egui::ScrollArea::vertical()
                    .auto_shrink([false, false])
                    .show(ui, |ui| {
                        if snapshot.phase != Phase::Ready || !ctx.input(|i| i.focused) {
                            self.inputs.reveal = false;
                        }
                        ui.add_enabled_ui(!self.update.installing, |ui| {
                            join_card(ui, &mut self.inputs, &mut self.clipboard, &self.backend, &snapshot);
                        });
                        if snapshot.open_port.is_some() {
                            status_card(ui, &snapshot, &mut self.inputs, &self.backend);
                        } else {
                            self.inputs.port = None;
                        }
                        if snapshot.phase == Phase::Ready {
                            account_card(ui, &snapshot, &self.backend, &mut self.clipboard, &mut self.inputs);
                        }
                        ui.collapsing("连接日志", |ui| log_card(ui, &snapshot));
                        ui.add_space(4.0);
                    });
            });
    }
}

fn main() -> eframe::Result<()> {
    let options = eframe::NativeOptions {
        viewport: egui::ViewportBuilder::default()
            .with_decorations(false)
            .with_inner_size([650.0, 302.0])
            .with_min_inner_size([492.0, 286.0])
            .with_resizable(true),
        ..Default::default()
    };

    eframe::run_native(
        concat!("Ayaka 协作轻量端 v", env!("CARGO_PKG_VERSION")),
        options,
        Box::new(|cc| Ok(Box::new(App::new(cc)))),
    )
}

// ==================== 主题 / 通用 ====================

fn title_bar(ctx: &egui::Context, update: &mut update::Update, idle: bool) {
    use egui::{Align2, Color32, FontId, Sense, ViewportCommand};
    let blue = Color32::from_rgb(0, 179, 249);
    egui::TopBottomPanel::top("ayaka")
        .exact_height(48.0)
        .frame(egui::Frame::none().fill(blue))
        .show(ctx, |ui| {
            let rect = ui.max_rect();
            let mut drag = rect;
            drag.max.x -= 202.0;
            if ui.interact(drag, ui.id().with("drag"), Sense::drag()).drag_started() {
                ctx.send_viewport_cmd(ViewportCommand::StartDrag);
            }
            let p = ui.painter();
            p.text(rect.left_center() + egui::vec2(16.0, 0.0), Align2::LEFT_CENTER,
                "Ayaka", FontId::proportional(18.0), Color32::WHITE);
            let center = rect.center().x.min(rect.right() - 260.0);
            let pill = egui::Rect::from_center_size(egui::pos2(center, rect.center().y), egui::vec2(104.0, 29.0));
            p.rect_filled(pill, 15.0, Color32::WHITE);
            p.text(pill.center(), Align2::CENTER_CENTER, "协作轻量端", FontId::proportional(14.0), ACCENT);
            let hit = egui::Rect::from_center_size(rect.right_center() - egui::vec2(142.0, 0.0), egui::vec2(120.0, 32.0));
            let enabled = update.enabled(idle);
            let response = ui.interact(hit, ui.id().with("update"), if enabled { Sense::click() } else { Sense::hover() })
                .on_hover_text(update.hint());
            if response.hovered() && enabled { p.rect_filled(hit, 6.0, Color32::from_white_alpha(42)); }
            p.text(hit.center(), Align2::CENTER_CENTER, &update.label, FontId::proportional(14.0), Color32::WHITE);
            if enabled && response.clicked() { update.start(); }
            for (offset, glyph, command) in [
                (60.0, "−", ViewportCommand::Minimized(true)),
                (24.0, "×", ViewportCommand::Close),
            ] {
                let pos = rect.right_center() - egui::vec2(offset, 0.0);
                let hit = egui::Rect::from_center_size(pos, egui::vec2(34.0, 34.0));
                let response = ui.interact(hit, ui.id().with(glyph), Sense::click());
                if response.hovered() { p.rect_filled(hit, 6.0, Color32::from_white_alpha(42)); }
                p.text(pos, Align2::CENTER_CENTER, glyph, FontId::proportional(20.0), Color32::WHITE);
                if response.clicked() { ctx.send_viewport_cmd(command); }
            }
        });
}

fn app_style() -> egui::Style {
    let mut style = egui::Style::default();
    style.spacing.item_spacing = egui::vec2(8.0, 8.0);
    style.visuals = egui::Visuals::light();
    style.visuals.panel_fill = FORM_BG;
    style.visuals.window_fill = CARD_BG;
    style.visuals.override_text_color = Some(TEXT);
    style
}

fn install_fonts(ctx: &egui::Context) {
    let mut fonts = egui::FontDefinitions::default();

    for path in [
        "C:\\Windows\\Fonts\\msyh.ttc",
        "C:\\Windows\\Fonts\\msyhbd.ttc",
        "C:\\Windows\\Fonts\\simhei.ttf",
    ] {
        if let Ok(bytes) = std::fs::read(path) {
            fonts
                .font_data
                .insert("cjk".to_owned(), egui::FontData::from_owned(bytes).into());
            if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Proportional) {
                list.insert(0, "cjk".to_owned());
            }
            if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Monospace) {
                list.push("cjk".to_owned());
            }
            break;
        }
    }

    if let Ok(bytes) = std::fs::read("C:\\Windows\\Fonts\\consola.ttf") {
        fonts
            .font_data
            .insert("consolas".to_owned(), egui::FontData::from_owned(bytes).into());
        if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Monospace) {
            list.insert(0, "consolas".to_owned());
        }
    }

    ctx.set_fonts(fonts);
}

fn kind_color(kind: Kind) -> egui::Color32 {
    match kind {
        Kind::Normal => TEXT,
        Kind::Success => SUCCESS,
        Kind::Error => ERROR,
    }
}

fn card<R>(ui: &mut egui::Ui, add: impl FnOnce(&mut egui::Ui) -> R) -> R {
    let width = ui.available_width();
    egui::Frame::none()
        .fill(CARD_BG)
        .stroke(egui::Stroke::new(1.0_f32, BORDER))
        .rounding(egui::Rounding::same(10.0))
        .inner_margin(egui::Margin::same(16.0))
        .show(ui, |ui| {
            ui.set_min_width((width - 32.0).max(0.0));
            add(ui)
        })
        .inner
}

fn header(ui: &mut egui::Ui, icon: egui::ImageSource<'static>, title: &str) {
    ui.horizontal(|ui| {
        ui.add(egui::Image::new(icon).fit_to_exact_size(egui::vec2(18.0, 18.0)));
        ui.add_space(6.0);
        ui.label(egui::RichText::new(title).size(16.0).strong().color(TEXT));
    });
}

fn field_label(ui: &mut egui::Ui, text: &str) {
    ui.label(egui::RichText::new(text).size(12.0).color(MUTED));
}

fn input_frame(ui: &mut egui::Ui, width: f32, widget: impl egui::Widget) -> egui::Response {
    egui::Frame::none()
        .fill(egui::Color32::WHITE)
        .stroke(egui::Stroke::new(1.0_f32, FIELD_BORDER))
        .rounding(egui::Rounding::same(6.0))
        .inner_margin(egui::Margin::symmetric(8.0, 5.0))
        .show(ui, |ui| {
            ui.set_width(width);
            ui.add(widget)
        })
        .inner
}

fn button(text: &str, primary: bool, width: f32) -> egui::Button<'static> {
    let text_color = if primary { ACCENT } else { TEXT };
    let fill = SECONDARY;
    egui::Button::new(egui::RichText::new(text).size(14.0).color(text_color))
        .fill(fill)
        .stroke(egui::Stroke::new(1.0_f32, if primary { ACCENT } else { FIELD_BORDER }))
        .rounding(egui::Rounding::same(6.0))
        .min_size(egui::vec2(width, 32.0))
}

fn copy_to_clipboard(clipboard: &mut Option<arboard::Clipboard>, text: &str) {
    if text.is_empty() {
        return;
    }
    if let Some(clipboard) = clipboard.as_mut() {
        let _ = clipboard.set_text(text.to_string());
    }
}

// ==================== 卡片 ====================

fn join_card(
    ui: &mut egui::Ui,
    inputs: &mut Inputs,
    clipboard: &mut Option<arboard::Clipboard>,
    backend: &Backend,
    model: &Model,
) {
    let idle = matches!(model.phase, Phase::Idle | Phase::Error);
    card(ui, |ui| {
        header(ui, ICON_CODE, if idle { "加入协作" } else { "协作状态" });
        if idle {
            let width = ui.available_width() - 154.0;
            ui.horizontal(|ui| {
                ui.add_sized([54.0, 30.0], egui::Label::new("邀请码"));
                input_frame(ui, width, egui::TextEdit::singleline(&mut inputs.code)
                    .frame(false).font(egui::TextStyle::Monospace)
                    .hint_text("A/XXXX-XXXX-XXXX-XXXX").desired_width(width));
                if ui.add(button("粘贴", false, 62.0)).clicked() {
                    if let Some(text) = clipboard.as_mut().and_then(|c| c.get_text().ok()) {
                        inputs.code = text.trim().to_owned();
                    }
                }
            });
            ui.horizontal(|ui| {
                ui.add_sized([54.0, 30.0], egui::Label::new("显示名"));
                let w = width - 48.0;
                let name = input_frame(ui, w, egui::TextEdit::singleline(&mut inputs.name)
                    .frame(false).hint_text("选填，默认 guest").desired_width(w));
                let enabled = !inputs.code.trim().is_empty();
                let join = ui.add_enabled(enabled, button("加入协作", true, 110.0));
                let enter = name.lost_focus() && ui.input(|i| i.key_pressed(egui::Key::Enter));
                if enabled && (join.clicked() || enter) {
                    backend.send(Cmd::Join { code: inputs.code.clone(), name: inputs.name.clone() });
                }
            });
            field_label(ui, "请妥善保管邀请码。加入后将自动配对协作账号。");
            if model.phase == Phase::Error {
                ui.colored_label(ERROR, &model.status);
            }
        } else {
            ui.horizontal_wrapped(|ui| {
                let label = if model.open_port.is_some() { "断开" } else { "取消" };
                if ui.add(button(label, false, 72.0)).clicked() {
                    inputs.reveal = false;
                    backend.send(Cmd::Disconnect);
                }
                ui.colored_label(kind_color(model.status_kind), &model.status);
            });
            if !model.network.is_empty() { field_label(ui, &model.network); }
        }
    });
}

fn status_card(ui: &mut egui::Ui, model: &Model, inputs: &mut Inputs, backend: &Backend) {
    card(ui, |ui| {
        header(ui, ICON_WLAN, "访问房主服务");
        let Some(primary) = model.open_port else { return };
        let mut port = inputs.port.filter(|p| model.languages.iter().any(|(_, v)| v == p))
            .unwrap_or(primary);
        ui.horizontal_wrapped(|ui| {
            let label = model.languages.iter().find(|(_, p)| *p == port)
                .map_or("English", |(name, _)| name.as_str());
            egui::ComboBox::from_id_salt("language").selected_text(label).width(116.0).show_ui(ui, |ui| {
                for (name, value) in &model.languages {
                    ui.selectable_value(&mut port, *value, name);
                }
            });
            ui.add(egui::Image::new(ICON_SHARE).fit_to_exact_size(egui::vec2(14.0, 14.0)));
            ui.label(egui::RichText::new(format!("http://127.0.0.1:{port}")).monospace().color(LINK));
            if ui.add_enabled(model.phase == Phase::Ready, button("打开协作页面", true, 122.0)).clicked() {
                backend.send(Cmd::Open(port));
            }
        });
        inputs.port = Some(port);
    });
}

fn account_card(
    ui: &mut egui::Ui,
    model: &Model,
    backend: &Backend,
    clipboard: &mut Option<arboard::Clipboard>,
    inputs: &mut Inputs,
) {
    card(ui, |ui| {
        header(ui, ICON_EMAIL, "协作账号");
        ui.label(egui::RichText::new(&model.pair_info).size(12.5).color(kind_color(model.pair_kind)));
        if !model.email.is_empty() {
            ui.horizontal_wrapped(|ui| {
                ui.add(egui::Image::new(ICON_EMAIL).fit_to_exact_size(egui::vec2(15.0,15.0)));
                field_label(ui, "邮箱");
                ui.monospace(&model.email);
                if ui.add(button("复制邮箱", false, 84.0)).clicked() {
                    copy_to_clipboard(clipboard, &model.email);
                }
            });
        }
        if !model.password.is_empty() {
            ui.horizontal_wrapped(|ui| {
                ui.add(egui::Image::new(ICON_LOCK).fit_to_exact_size(egui::vec2(15.0,15.0)));
                field_label(ui, "密码");
                ui.monospace(if inputs.reveal { model.password.as_str() } else { "••••••••••••" });
                if ui.add(button(if inputs.reveal { "隐藏" } else { "显示" }, false, 56.0)).clicked() {
                    inputs.reveal = !inputs.reveal;
                }
                if ui.add(button("复制密码", false, 84.0)).clicked() {
                    copy_to_clipboard(clipboard, &model.password);
                    inputs.reveal = false;
                }
            });
        }
        if model.retry_visible {
            ui.horizontal_wrapped(|ui| {
                ui.add(egui::Image::new(ICON_REFRESH).fit_to_exact_size(egui::vec2(14.0,14.0)));
                field_label(ui, "显示名");
                ui.add(egui::TextEdit::singleline(&mut inputs.name).desired_width(148.0));
                if ui.add(button("重试配对", false, 96.0)).clicked() {
                    inputs.reveal = false;
                    backend.send(Cmd::RetryPair { name: inputs.name.clone() });
                }
            });
        }
    });
}

fn log_card(ui: &mut egui::Ui, model: &Model) {
    card(ui, |ui| {
        ui.horizontal(|ui| {
            ui.add(egui::Image::new(ICON_LOG).fit_to_exact_size(egui::vec2(18.0, 18.0)));
            ui.add_space(6.0);
            ui.label(egui::RichText::new("最近活动").size(16.0).strong().color(TEXT));
        });
        ui.add_space(8.0);

        egui::Frame::none()
            .fill(LOG_BG)
            .stroke(egui::Stroke::new(1.0_f32, FIELD_BORDER))
            .rounding(egui::Rounding::same(6.0))
            .inner_margin(egui::Margin::same(8.0))
            .show(ui, |ui| {
                egui::ScrollArea::vertical()
                    .max_height(100.0)
                    .auto_shrink([false, false])
                    .stick_to_bottom(true)
                    .show(ui, |ui| {
                        ui.set_width(ui.available_width());
                        for line in &model.logs {
                            ui.label(
                                egui::RichText::new(line)
                                    .monospace()
                                    .size(11.5)
                                    .color(TEXT),
                            );
                        }
                    });
            });
    });
}
