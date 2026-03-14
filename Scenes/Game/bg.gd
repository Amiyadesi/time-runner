extends CanvasLayer

# When `save_viewport` is toggled on, the next frame's viewport
# contents will be written out to a PNG file in the project folder.
#
# You can flip this on in the inspector while running the scene, or
# set `save_viewport` from script.  The flag automatically resets
# after one capture so you don't continuously spam files.

@export var save_viewport := true 
@export var save_filename := "screenshot1.png"

func _ready() -> void:
	await  get_tree().create_timer(.3).timeout
	call_deferred("_do_save")

func _set_save_viewport(value):
	save_viewport = value
	if save_viewport:
		# queue the write for the next idle frame; the actual image is
		# captured in _process so that the viewport texture is ready.
		call_deferred("_do_save")

func _do_save():
	# reset the flag immediately so the behaviour is one-shot
	save_viewport = false
	var vp = get_viewport()
	if vp == null:
		push_error("Cannot save viewport image: no viewport")
		return
	var tex = vp.get_texture()
	if tex == null:
		push_error("Viewport has no texture to capture")
		return
	var img = tex.get_image()
	if img == null:
		push_error("Failed to obtain image data from viewport texture")
		return

	

	var path = "res://" + save_filename
	var err = img.save_png(path)
	if err != OK:
		push_error("Error saving viewport image: %s" % err)
	else:
		print("Viewport image written to %s" % path)
